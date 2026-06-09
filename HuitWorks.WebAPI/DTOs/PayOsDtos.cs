using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace HuitWorks.WebAPI.DTOs
{
    public sealed class CreatePayOsPaymentRequest
    {
        [Required]
        public string IdUser { get; set; } = null!;

        [Required]
        public string IdPackage { get; set; } = null!;

        [StringLength(255)]
        public string? Description { get; set; }

        [StringLength(100)]
        public string? BuyerName { get; set; }

        [RegularExpression(@"^$|^(\+84|84)?[0-9]{9,10}$|^0[0-9]{9}$", ErrorMessage = "Số điện thoại không hợp lệ. Vui lòng nhập số điện thoại Việt Nam hoặc để trống.")]
        public string? BuyerPhone { get; set; }

        [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
        public string? BuyerEmail { get; set; }

        [Url]
        public string? ReturnUrl { get; set; }

        [Url]
        public string? CancelUrl { get; set; }
    }

    public sealed class CreatePayOsPaymentResponse
    {
        public long OrderCode { get; set; }
        public string PaymentLinkId { get; set; } = string.Empty;
        public string CheckoutUrl { get; set; } = string.Empty;
        public string? QrCode { get; set; }
        public DateTimeOffset? ExpiredAt { get; set; }
        public string? AccountNumber { get; set; }
        public string? AccountName { get; set; }
        public string? Bin { get; set; }
    }

    public sealed class PayOsReturnQuery
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("id")]
        public string? PaymentLinkId { get; set; }

        [JsonPropertyName("cancel")]
        public bool? Cancel { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("orderCode")]
        public long? OrderCode { get; set; }
    }

    public sealed class PayOsReturnDto
    {
        public bool IsSuccess { get; set; }
        public bool IsCancelled { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public long? OrderCode { get; set; }
        public string? PaymentLinkId { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public sealed class PayOsWebhookRequest
    {
        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("desc")]
        public string Desc { get; set; } = string.Empty;

        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public PayOsWebhookData Data { get; set; } = new();

        [JsonPropertyName("signature")]
        public string Signature { get; set; } = string.Empty;
    }

    public sealed class PayOsWebhookData
    {
        [JsonPropertyName("orderCode")]
        public long OrderCode { get; set; }

        [JsonPropertyName("amount")]
        public long Amount { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("accountNumber")]
        public string? AccountNumber { get; set; }

        [JsonPropertyName("reference")]
        public string? Reference { get; set; }

        [JsonPropertyName("transactionDateTime")]
        public string? TransactionDateTime { get; set; }

        [JsonPropertyName("currency")]
        public string? Currency { get; set; }

        [JsonPropertyName("paymentLinkId")]
        public string? PaymentLinkId { get; set; }

        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("desc")]
        public string? Desc { get; set; }

        [JsonPropertyName("counterAccountBankId")]
        public string? CounterAccountBankId { get; set; }

        [JsonPropertyName("counterAccountBankName")]
        public string? CounterAccountBankName { get; set; }

        [JsonPropertyName("counterAccountName")]
        public string? CounterAccountName { get; set; }

        [JsonPropertyName("counterAccountNumber")]
        public string? CounterAccountNumber { get; set; }

        [JsonPropertyName("virtualAccountName")]
        public string? VirtualAccountName { get; set; }

        [JsonPropertyName("virtualAccountNumber")]
        public string? VirtualAccountNumber { get; set; }
    }

    public sealed class PayOsWebhookResponse
    {
        [JsonPropertyName("code")]
        public string Code { get; set; } = "00";

        [JsonPropertyName("desc")]
        public string Desc { get; set; } = "success";
    }
}
