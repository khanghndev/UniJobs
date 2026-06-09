using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using HuitWorks.WebAPI.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HuitWorks.WebAPI.Services
{
    public sealed class PayOsSettings
    {
        public string ClientId { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
        public string ChecksumKey { get; set; } = string.Empty;
        public string? PartnerCode { get; set; }
        public string BaseUrl { get; set; } = "https://api-merchant.payos.vn";
        public string CreateEndpoint { get; set; } = "/v2/payment-requests";
        public string ReturnUrl { get; set; } = string.Empty;
        public string CancelUrl { get; set; } = string.Empty;
        public string WebhookUrl { get; set; } = string.Empty;
        public int PaymentExpiryMinutes { get; set; } = 15;
    }

    public sealed record PayOsItem(
        string Name,
        long Quantity,
        long Price,
        string? Unit);

    public sealed record PayOsPaymentRequest(
        long OrderCode,
        long Amount,
        string Description,
        string CancelUrl,
        string ReturnUrl,
        DateTimeOffset? ExpiredAt,
        string? BuyerName,
        string? BuyerEmail,
        string? BuyerPhone,
        IReadOnlyCollection<PayOsItem>? Items);

    public sealed class PayOsPaymentLinkResult
    {
        public bool IsSuccess { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Desc { get; init; } = string.Empty;
        public long OrderCode { get; init; }
        public long Amount { get; init; }
        public string? PaymentLinkId { get; init; }
        public string? CheckoutUrl { get; init; }
        public string? QrCode { get; init; }
        public DateTimeOffset? ExpiredAt { get; init; }
        public string? Bin { get; init; }
        public string? AccountNumber { get; init; }
        public string? AccountName { get; init; }
        public string? Currency { get; init; }
        public string? ResponseSignature { get; init; }
    }

    public interface IPayOsService
    {
        Task<PayOsPaymentLinkResult> CreatePaymentLinkAsync(PayOsPaymentRequest request, CancellationToken cancellationToken = default);
        bool VerifyWebhookSignature(PayOsWebhookData data, string signature);
        string BuildCheckoutUrl(string? checkoutUrl, string? paymentLinkId);
    }

    public sealed class PayOsService : IPayOsService
    {
        private readonly HttpClient _httpClient;
        private readonly PayOsSettings _settings;
        private readonly ILogger<PayOsService> _logger;
        private readonly JsonSerializerOptions _serializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public PayOsService(HttpClient httpClient, IOptions<PayOsSettings> options, ILogger<PayOsService> logger)
        {
            _httpClient = httpClient;
            _settings = options.Value;
            _logger = logger;

            if (_httpClient.BaseAddress == null && Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var baseUri))
            {
                _httpClient.BaseAddress = baseUri;
            }

            ConfigureDefaultHeaders();
        }

        public async Task<PayOsPaymentLinkResult> CreatePaymentLinkAsync(PayOsPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var endpoint = string.IsNullOrWhiteSpace(_settings.CreateEndpoint)
                ? "/v2/payment-requests"
                : _settings.CreateEndpoint;

            var payload = BuildCreatePayload(request);

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload, _serializerOptions), Encoding.UTF8, "application/json")
            };

            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("PayOS trả về lỗi HTTP {StatusCode}: {Raw}", response.StatusCode, raw);
                return new PayOsPaymentLinkResult
                {
                    IsSuccess = false,
                    Code = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture),
                    Desc = "Không thể tạo link thanh toán PayOS."
                };
            }

            PayOsApiResponse? apiResponse;
            try
            {
                apiResponse = JsonSerializer.Deserialize<PayOsApiResponse>(raw, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Không thể parse phản hồi PayOS: {Raw}", raw);
                return new PayOsPaymentLinkResult
                {
                    IsSuccess = false,
                    Code = "PARSE_ERROR",
                    Desc = "Không thể đọc phản hồi PayOS."
                };
            }

            if (apiResponse?.Data == null)
            {
                _logger.LogError("PayOS trả về payload rỗng: {Raw}", raw);
                return new PayOsPaymentLinkResult
                {
                    IsSuccess = false,
                    Code = apiResponse?.Code ?? "UNKNOWN",
                    Desc = apiResponse?.Desc ?? "empty response"
                };
            }

            return new PayOsPaymentLinkResult
            {
                IsSuccess = string.Equals(apiResponse.Code, "00", StringComparison.OrdinalIgnoreCase),
                Code = apiResponse.Code,
                Desc = apiResponse.Desc,
                OrderCode = apiResponse.Data.OrderCode,
                Amount = apiResponse.Data.Amount,
                PaymentLinkId = apiResponse.Data.PaymentLinkId,
                CheckoutUrl = BuildCheckoutUrl(apiResponse.Data.CheckoutUrl, apiResponse.Data.PaymentLinkId),
                QrCode = apiResponse.Data.QrCode,
                ExpiredAt = apiResponse.Data.ExpiredAtUnix.HasValue
                    ? DateTimeOffset.FromUnixTimeSeconds(apiResponse.Data.ExpiredAtUnix.Value)
                    : null,
                Bin = apiResponse.Data.Bin,
                AccountNumber = apiResponse.Data.AccountNumber,
                AccountName = apiResponse.Data.AccountName,
                Currency = apiResponse.Data.Currency,
                ResponseSignature = apiResponse.Signature
            };
        }

        public bool VerifyWebhookSignature(PayOsWebhookData data, string signature)
        {
            if (string.IsNullOrWhiteSpace(signature))
            {
                return false;
            }

            var canonical = BuildCanonicalString(data);
            var computed = ComputeSignature(canonical);
            return string.Equals(computed, signature, StringComparison.OrdinalIgnoreCase);
        }

        public string BuildCheckoutUrl(string? checkoutUrl, string? paymentLinkId)
        {
            if (!string.IsNullOrWhiteSpace(checkoutUrl))
            {
                return checkoutUrl;
            }

            if (!string.IsNullOrWhiteSpace(paymentLinkId))
            {
                return $"https://pay.payos.vn/web/{paymentLinkId}";
            }

            return string.Empty;
        }

        private Dictionary<string, object?> BuildCreatePayload(PayOsPaymentRequest request)
        {
            var payload = new Dictionary<string, object?>
            {
                ["orderCode"] = request.OrderCode,
                ["amount"] = request.Amount,
                ["description"] = request.Description,
                ["cancelUrl"] = request.CancelUrl,
                ["returnUrl"] = request.ReturnUrl
            };

            if (!string.IsNullOrWhiteSpace(request.BuyerName))
            {
                payload["buyerName"] = request.BuyerName;
            }

            if (!string.IsNullOrWhiteSpace(request.BuyerPhone))
            {
                payload["buyerPhone"] = request.BuyerPhone;
            }

            if (!string.IsNullOrWhiteSpace(request.BuyerEmail))
            {
                payload["buyerEmail"] = request.BuyerEmail;
            }

            if (request.Items is { Count: > 0 })
            {
                payload["items"] = request.Items.Select(item => new Dictionary<string, object?>
                {
                    ["name"] = item.Name,
                    ["quantity"] = item.Quantity,
                    ["price"] = item.Price,
                    ["unit"] = item.Unit
                }).ToArray();
            }

            if (request.ExpiredAt.HasValue)
            {
                payload["expiredAt"] = request.ExpiredAt.Value.ToUnixTimeSeconds();
            }

            payload["signature"] = BuildCreateSignature(request);
            return payload;
        }

        private string BuildCreateSignature(PayOsPaymentRequest request)
        {
            var map = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["amount"] = request.Amount.ToString(CultureInfo.InvariantCulture),
                ["cancelUrl"] = request.CancelUrl,
                ["description"] = request.Description,
                ["orderCode"] = request.OrderCode.ToString(CultureInfo.InvariantCulture),
                ["returnUrl"] = request.ReturnUrl
            };

            var canonical = string.Join("&", map.Select(kvp => $"{kvp.Key}={kvp.Value}"));
            return ComputeSignature(canonical);
        }

        private string BuildCanonicalString(PayOsWebhookData data)
        {
            var pairs = new List<KeyValuePair<string, string>>();
            foreach (var property in typeof(PayOsWebhookData).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                var jsonName = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                               ?? char.ToLowerInvariant(property.Name[0]) + property.Name[1..];

                var raw = property.GetValue(data);
                pairs.Add(new KeyValuePair<string, string>(jsonName, NormalizeValue(raw)));
            }

            return string.Join("&", pairs
                .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
                .Select(kvp => $"{kvp.Key}={kvp.Value}"));
        }

        private static string NormalizeValue(object? value)
        {
            return value switch
            {
                null => string.Empty,
                string s => s,
                bool b => b ? "true" : "false",
                DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                DateTimeOffset dto => dto.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            };
        }

        private string ComputeSignature(string canonical)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_settings.ChecksumKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical));
            var builder = new StringBuilder(hash.Length * 2);
            foreach (var b in hash)
            {
                builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private void ConfigureDefaultHeaders()
        {
            if (!string.IsNullOrWhiteSpace(_settings.ClientId) &&
                !_httpClient.DefaultRequestHeaders.Contains("x-client-id"))
            {
                _httpClient.DefaultRequestHeaders.Add("x-client-id", _settings.ClientId);
            }

            if (!string.IsNullOrWhiteSpace(_settings.ApiKey) &&
                !_httpClient.DefaultRequestHeaders.Contains("x-api-key"))
            {
                _httpClient.DefaultRequestHeaders.Add("x-api-key", _settings.ApiKey);
            }

            if (!string.IsNullOrWhiteSpace(_settings.PartnerCode) &&
                !_httpClient.DefaultRequestHeaders.Contains("x-partner-code"))
            {
                _httpClient.DefaultRequestHeaders.Add("x-partner-code", _settings.PartnerCode);
            }
        }

        private sealed class PayOsApiResponse
        {
            [JsonPropertyName("code")]
            public string Code { get; set; } = string.Empty;

            [JsonPropertyName("desc")]
            public string Desc { get; set; } = string.Empty;

            [JsonPropertyName("data")]
            public PayOsApiData? Data { get; set; }

            [JsonPropertyName("signature")]
            public string? Signature { get; set; }
        }

        private sealed class PayOsApiData
        {
            [JsonPropertyName("bin")]
            public string? Bin { get; set; }

            [JsonPropertyName("accountNumber")]
            public string? AccountNumber { get; set; }

            [JsonPropertyName("accountName")]
            public string? AccountName { get; set; }

            [JsonPropertyName("currency")]
            public string? Currency { get; set; }

            [JsonPropertyName("paymentLinkId")]
            public string? PaymentLinkId { get; set; }

            [JsonPropertyName("amount")]
            public long Amount { get; set; }

            [JsonPropertyName("description")]
            public string? Description { get; set; }

            [JsonPropertyName("orderCode")]
            public long OrderCode { get; set; }

            [JsonPropertyName("status")]
            public string? Status { get; set; }

            [JsonPropertyName("expiredAt")]
            public long? ExpiredAtUnix { get; set; }

            [JsonPropertyName("checkoutUrl")]
            public string? CheckoutUrl { get; set; }

            [JsonPropertyName("qrCode")]
            public string? QrCode { get; set; }
        }
    }
}
