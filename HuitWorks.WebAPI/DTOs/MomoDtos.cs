using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace HuitWorks.WebAPI.DTOs
{
    public sealed class CreateMomoPaymentRequest
    {
        [Required]
        public string IdUser { get; set; } = null!;

        [Required]
        public string IdPackage { get; set; } = null!;

        [StringLength(255)]
        public string? OrderInfo { get; set; }

        [RegularExpression("vi|en", ErrorMessage = "Lang must be 'vi' or 'en'.")]
        public string? Lang { get; set; }

        [Url]
        public string? ReturnUrl { get; set; }

        [Url]
        public string? IpnUrl { get; set; }
    }

    public sealed class CreateMomoPaymentResponse
    {
        public string PayUrl { get; set; } = string.Empty;
        public string? Deeplink { get; set; }
        public string? QrCodeUrl { get; set; }
        public string OrderId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
    }

    public sealed class MomoReturnDto
    {
        public bool IsSuccess { get; set; }
        public int ResultCode { get; set; }
        public string Message { get; set; } = string.Empty;
        public string OrderId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
    }

    public sealed class MomoIpnResponse
    {
        [JsonPropertyName("resultCode")]
        public int ResultCode { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;
    }

    public sealed class MomoCallbackRequest
    {
        [JsonPropertyName("partnerCode")]
        public string? PartnerCode { get; set; }

        [JsonPropertyName("orderId")]
        public string? OrderId { get; set; }

        [JsonPropertyName("requestId")]
        public string? RequestId { get; set; }

        [JsonPropertyName("amount")]
        public long Amount { get; set; }

        [JsonPropertyName("orderInfo")]
        public string? OrderInfo { get; set; }

        [JsonPropertyName("orderType")]
        public string? OrderType { get; set; }

        [JsonPropertyName("transId")]
        public long TransId { get; set; }

        [JsonPropertyName("resultCode")]
        public int ResultCode { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("payType")]
        public string? PayType { get; set; }

        [JsonPropertyName("responseTime")]
        public long ResponseTime { get; set; }

        [JsonPropertyName("extraData")]
        public string? ExtraData { get; set; }

        [JsonPropertyName("signature")]
        public string? Signature { get; set; }
    }
}
