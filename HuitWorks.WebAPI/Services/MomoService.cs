using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HuitWorks.WebAPI.Services
{
    public sealed class MomoSettings
    {
        public string PartnerCode { get; set; } = string.Empty;
        public string AccessKey { get; set; } = string.Empty;
        public string SecretKey { get; set; } = string.Empty;
        public string CreateEndpoint { get; set; } = "https://test-payment.momo.vn/v2/gateway/api/create";
        public string ReturnUrl { get; set; } = string.Empty;
        public string IpnUrl { get; set; } = string.Empty;
        public string PartnerName { get; set; } = "JobConnect";
        public string StoreId { get; set; } = "JobConnectStore";
        public string RequestType { get; set; } = "captureWallet";
        public string Lang { get; set; } = "vi";
    }

    public sealed record MomoPaymentRequest(
        string OrderId,
        string RequestId,
        decimal Amount,
        string OrderInfo,
        string ExtraData,
        string? ReturnUrl,
        string? IpnUrl,
        string? Lang,
        string? RequestType);

    public sealed class MomoCreatePaymentResult
    {
        public bool IsSuccess { get; init; }
        public int ResultCode { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? PayUrl { get; init; }
        public string? QrCodeUrl { get; init; }
        public string? Deeplink { get; init; }
        public string? OrderId { get; init; }
        public string? RequestId { get; init; }
    }

    public sealed record MomoCallbackData(
        string PartnerCode,
        string OrderId,
        string RequestId,
        long Amount,
        string OrderInfo,
        string OrderType,
        long TransId,
        int ResultCode,
        string Message,
        string PayType,
        long ResponseTime,
        string ExtraData,
        string Signature);

    public interface IMomoService
    {
        Task<MomoCreatePaymentResult> CreatePaymentAsync(MomoPaymentRequest request, CancellationToken cancellationToken = default);
        bool ValidateSignature(MomoCallbackData callback);
    }

    public sealed class MomoService : IMomoService
    {
        private readonly HttpClient _httpClient;
        private readonly MomoSettings _settings;
        private readonly ILogger<MomoService> _logger;
        private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

        public MomoService(HttpClient httpClient, IOptions<MomoSettings> options, ILogger<MomoService> logger)
        {
            _httpClient = httpClient;
            _settings = options.Value;
            _logger = logger;

            if (httpClient.BaseAddress == null && Uri.TryCreate(_settings.CreateEndpoint, UriKind.Absolute, out var baseUri))
            {
                _httpClient.BaseAddress = new Uri(baseUri.GetLeftPart(UriPartial.Authority));
            }
        }

        public async Task<MomoCreatePaymentResult> CreatePaymentAsync(MomoPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var amount = Math.Round(request.Amount, 0, MidpointRounding.AwayFromZero);
            var redirectUrl = string.IsNullOrWhiteSpace(request.ReturnUrl) ? _settings.ReturnUrl : request.ReturnUrl!;
            var ipnUrl = string.IsNullOrWhiteSpace(request.IpnUrl) ? _settings.IpnUrl : request.IpnUrl!;
            var lang = string.IsNullOrWhiteSpace(request.Lang) ? _settings.Lang : request.Lang!;
            var requestType = string.IsNullOrWhiteSpace(request.RequestType) ? _settings.RequestType : request.RequestType!;

            var extraData = request.ExtraData ?? string.Empty;
            var orderInfo = string.IsNullOrWhiteSpace(request.OrderInfo) ? "Thanh toán MoMo" : request.OrderInfo;

            var body = new Dictionary<string, object?>
            {
                ["partnerCode"] = _settings.PartnerCode,
                ["partnerName"] = _settings.PartnerName,
                ["storeId"] = _settings.StoreId,
                ["requestId"] = request.RequestId,
                ["orderId"] = request.OrderId,
                ["amount"] = ((long)amount).ToString(CultureInfo.InvariantCulture),
                ["orderInfo"] = orderInfo,
                ["redirectUrl"] = redirectUrl,
                ["ipnUrl"] = ipnUrl,
                ["lang"] = lang,
                ["extraData"] = extraData,
                ["requestType"] = requestType,
                ["accessKey"] = _settings.AccessKey,
                ["autoCapture"] = true,
                ["orderGroupId"] = string.Empty
            };

            var rawSignature = BuildCreateSignature((long)amount, ipnUrl, redirectUrl, request.OrderId, orderInfo, request.RequestId, extraData, requestType);
            body["signature"] = ComputeSignature(rawSignature);

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _settings.CreateEndpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            };

            using var httpResponse = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var responseContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogError("MoMo create payment failed with status {StatusCode}: {Response}", httpResponse.StatusCode, responseContent);
                return new MomoCreatePaymentResult
                {
                    IsSuccess = false,
                    Message = $"HTTP {(int)httpResponse.StatusCode}",
                    ResultCode = -1,
                    OrderId = request.OrderId,
                    RequestId = request.RequestId
                };
            }

            try
            {
                var apiResult = JsonSerializer.Deserialize<MomoCreateApiResponse>(responseContent, _jsonOptions);
                if (apiResult == null)
                {
                    _logger.LogError("MoMo create payment returned empty payload");
                    return new MomoCreatePaymentResult
                    {
                        IsSuccess = false,
                        Message = "Empty response",
                        ResultCode = -1,
                        OrderId = request.OrderId,
                        RequestId = request.RequestId
                    };
                }

                return new MomoCreatePaymentResult
                {
                    IsSuccess = apiResult.ResultCode == 0,
                    ResultCode = apiResult.ResultCode,
                    Message = apiResult.Message ?? string.Empty,
                    PayUrl = apiResult.PayUrl,
                    Deeplink = apiResult.Deeplink,
                    QrCodeUrl = apiResult.QrCodeUrl,
                    OrderId = apiResult.OrderId ?? request.OrderId,
                    RequestId = apiResult.RequestId ?? request.RequestId
                };
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Không thể parse phản hồi MoMo: {Response}", responseContent);
                return new MomoCreatePaymentResult
                {
                    IsSuccess = false,
                    Message = "Invalid response payload",
                    ResultCode = -1,
                    OrderId = request.OrderId,
                    RequestId = request.RequestId
                };
            }
        }

        public bool ValidateSignature(MomoCallbackData callback)
        {
            var rawSignature =
                $"accessKey={_settings.AccessKey}" +
                $"&amount={callback.Amount.ToString(CultureInfo.InvariantCulture)}" +
                $"&extraData={callback.ExtraData}" +
                $"&message={callback.Message}" +
                $"&orderId={callback.OrderId}" +
                $"&orderInfo={callback.OrderInfo}" +
                $"&orderType={callback.OrderType}" +
                $"&partnerCode={callback.PartnerCode}" +
                $"&payType={callback.PayType}" +
                $"&requestId={callback.RequestId}" +
                $"&responseTime={callback.ResponseTime.ToString(CultureInfo.InvariantCulture)}" +
                $"&resultCode={callback.ResultCode.ToString(CultureInfo.InvariantCulture)}" +
                $"&transId={callback.TransId.ToString(CultureInfo.InvariantCulture)}";

            var computedSignature = ComputeSignature(rawSignature);
            return string.Equals(computedSignature, callback.Signature, StringComparison.OrdinalIgnoreCase);
        }

        private string BuildCreateSignature(long amount, string ipnUrl, string returnUrl, string orderId, string orderInfo, string requestId, string extraData, string requestType)
        {
            var rawSignature =
                $"accessKey={_settings.AccessKey}" +
                $"&amount={amount.ToString(CultureInfo.InvariantCulture)}" +
                $"&extraData={extraData}" +
                $"&ipnUrl={ipnUrl}" +
                $"&orderId={orderId}" +
                $"&orderInfo={orderInfo}" +
                $"&partnerCode={_settings.PartnerCode}" +
                $"&redirectUrl={returnUrl}" +
                $"&requestId={requestId}" +
                $"&requestType={requestType}";

            return rawSignature;
        }

        private string ComputeSignature(string rawSignature)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_settings.SecretKey));
            var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawSignature));
            var builder = new StringBuilder(hashBytes.Length * 2);
            foreach (var b in hashBytes)
            {
                builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        private sealed class MomoCreateApiResponse
        {
            public int ResultCode { get; set; }
            public string? Message { get; set; }
            public string? PayUrl { get; set; }
            public string? RequestId { get; set; }
            public string? OrderId { get; set; }
            public string? Deeplink { get; set; }
            public string? QrCodeUrl { get; set; }
        }
    }
}
