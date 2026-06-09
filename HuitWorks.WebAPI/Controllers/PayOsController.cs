using System.Globalization;
using System.Text;
using System.Collections.Generic;
using HuitWorks.WebAPI.Data;
using HuitWorks.WebAPI.DTOs;
using HuitWorks.WebAPI.Models;
using HuitWorks.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HuitWorks.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public sealed class PayOsController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        private readonly IPayOsService _payOsService;
        private readonly PayOsSettings _settings;
        private readonly ILogger<PayOsController> _logger;
        private readonly IPushNotificationService _pushNotificationService;
        private readonly IInvoiceService _invoiceService;
        private readonly IEmailService _emailService;

        public PayOsController(
            JobConnectDbContext context,
            IPayOsService payOsService,
            IOptions<PayOsSettings> options,
            ILogger<PayOsController> logger,
            IPushNotificationService pushNotificationService,
            IInvoiceService invoiceService,
            IEmailService emailService)
        {
            _context = context;
            _payOsService = payOsService;
            _settings = options.Value;
            _logger = logger;
            _pushNotificationService = pushNotificationService;
            _invoiceService = invoiceService;
            _emailService = emailService;
        }

        [HttpPost("create-payment")]
        public async Task<ActionResult<CreatePayOsPaymentResponse>> CreatePayment([FromBody] CreatePayOsPaymentRequest request)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var userExists = await _context.Users.AnyAsync(u => u.IdUser == request.IdUser);
            if (!userExists)
            {
                return NotFound(new { message = "Người dùng không tồn tại." });
            }

            var package = await _context.SubscriptionPackages
                .FirstOrDefaultAsync(p => p.IdPackage == request.IdPackage && p.IsActive);
            if (package == null)
            {
                return NotFound(new { message = "Gói dịch vụ không tồn tại hoặc đã bị khoá." });
            }

            var orderCode = await GenerateOrderCodeAsync();
            var amount = (long)Math.Round(package.Price, MidpointRounding.AwayFromZero);
            var description = BuildDescription(package, request.Description);

            var returnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl) ? _settings.ReturnUrl : request.ReturnUrl!.Trim();
            var cancelUrl = string.IsNullOrWhiteSpace(request.CancelUrl) ? _settings.CancelUrl : request.CancelUrl!.Trim();

            if (string.IsNullOrWhiteSpace(returnUrl) || string.IsNullOrWhiteSpace(cancelUrl))
            {
                return StatusCode(500, new { message = "Chưa cấu hình PayOS returnUrl/cancelUrl." });
            }

            var expireAt = _settings.PaymentExpiryMinutes > 0
                ? DateTimeOffset.UtcNow.AddMinutes(_settings.PaymentExpiryMinutes)
                : (DateTimeOffset?)null;

            var items = new[]
            {
                new PayOsItem(
                    string.IsNullOrWhiteSpace(package.PackageName) ? "JobConnect" : package.PackageName,
                    1,
                    amount,
                    "package")
            };

            var paymentResult = await _payOsService.CreatePaymentLinkAsync(
                new PayOsPaymentRequest(
                    orderCode,
                    amount,
                    description,
                    cancelUrl,
                    returnUrl,
                    expireAt,
                    request.BuyerName,
                    request.BuyerEmail,
                    request.BuyerPhone,
                    items),
                HttpContext.RequestAborted);

            if (!paymentResult.IsSuccess || string.IsNullOrWhiteSpace(paymentResult.CheckoutUrl))
            {
                return StatusCode(502, new
                {
                    message = "Không thể tạo link thanh toán PayOS.",
                    paymentResult.Code,
                    paymentResult.Desc
                });
            }

            await EnsurePendingTransactionAsync(orderCode, request.IdUser, package);

            return Ok(new CreatePayOsPaymentResponse
            {
                OrderCode = orderCode,
                PaymentLinkId = paymentResult.PaymentLinkId ?? string.Empty,
                CheckoutUrl = paymentResult.CheckoutUrl ?? string.Empty,
                QrCode = paymentResult.QrCode,
                ExpiredAt = paymentResult.ExpiredAt,
                AccountName = paymentResult.AccountName,
                AccountNumber = paymentResult.AccountNumber,
                Bin = paymentResult.Bin
            });
        }

        [HttpGet("return")]
        public ActionResult<PayOsReturnDto> HandleReturn([FromQuery] PayOsReturnQuery query)
        {
            var isCancelled = query.Cancel.GetValueOrDefault();
            var isSuccess = string.Equals(query.Code, "00", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(query.Status, "PAID", StringComparison.OrdinalIgnoreCase) &&
                            !isCancelled;

            var message = isSuccess
                ? "Thanh toán thành công."
                : isCancelled
                    ? "Người dùng đã huỷ thanh toán."
                    : "Thanh toán chưa hoàn tất.";

            return Ok(new PayOsReturnDto
            {
                IsSuccess = isSuccess,
                IsCancelled = isCancelled,
                Code = query.Code ?? string.Empty,
                Status = query.Status ?? string.Empty,
                OrderCode = query.OrderCode,
                PaymentLinkId = query.PaymentLinkId,
                Message = message
            });
        }

        [HttpPost("webhook")]
        public async Task<ActionResult<PayOsWebhookResponse>> HandleWebhook([FromBody] PayOsWebhookRequest payload)
        {
            if (!_payOsService.VerifyWebhookSignature(payload.Data, payload.Signature))
            {
                _logger.LogWarning("Webhook PayOS bị từ chối do chữ ký không hợp lệ cho orderCode {OrderCode}", payload.Data?.OrderCode);
                return Unauthorized(new PayOsWebhookResponse { Code = "97", Desc = "Invalid signature" });
            }

            if (!payload.Success || !string.Equals(payload.Code, "00", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Webhook PayOS với trạng thái không thành công: {Code} - {Desc}", payload.Code, payload.Desc);
                return Ok(new PayOsWebhookResponse { Code = payload.Code, Desc = payload.Desc });
            }

            if (!string.Equals(payload.Data.Code, "00", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Giao dịch PayOS chưa hoàn tất: orderCode {OrderCode}, code {Code}", payload.Data.OrderCode, payload.Data.Code);
                
                // Gửi thông báo thất bại nếu có transaction
                var failedOrderCodeText = payload.Data.OrderCode.ToString(CultureInfo.InvariantCulture);
                var failedTransaction = await _context.JobTransactions.FindAsync(failedOrderCodeText);
                if (failedTransaction != null)
                {
                    await SendPaymentFailureNotificationAsync(failedTransaction.IdUser, failedTransaction.IdPackage, "PayOS");
                }
                
                return Ok(new PayOsWebhookResponse { Code = payload.Data.Code ?? "01", Desc = payload.Data.Desc ?? "Chưa hoàn tất" });
            }

            var orderCodeText = payload.Data.OrderCode.ToString(CultureInfo.InvariantCulture);
            var transaction = await _context.JobTransactions.FindAsync(orderCodeText);
            if (transaction == null)
            {
                _logger.LogWarning("Không tìm thấy giao dịch PayOS orderCode {OrderCode}", payload.Data.OrderCode);
                return NotFound(new PayOsWebhookResponse { Code = "01", Desc = "Order not found" });
            }

            var package = await _context.SubscriptionPackages.FindAsync(transaction.IdPackage);
            if (package == null)
            {
                _logger.LogWarning("Không tìm thấy gói đã mua {PackageId} cho orderCode {OrderCode}", transaction.IdPackage, orderCodeText);
                return NotFound(new PayOsWebhookResponse { Code = "01", Desc = "Package not found" });
            }

            var expectedAmount = (long)Math.Round(package.Price, MidpointRounding.AwayFromZero);
            if (expectedAmount != payload.Data.Amount)
            {
                _logger.LogWarning("Số tiền PayOS không khớp: expected {Expected} - actual {Actual}", expectedAmount, payload.Data.Amount);
                return BadRequest(new PayOsWebhookResponse { Code = "02", Desc = "Invalid amount" });
            }

            if (string.Equals(transaction.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new PayOsWebhookResponse { Code = "00", Desc = "Already processed" });
            }

            var paidAt = ParseTransactionTime(payload.Data.TransactionDateTime);

            transaction.Status = "Completed";
            transaction.PaymentMethod = "PAYOS";
            transaction.TransactionDate = paidAt;
            transaction.StartDate = paidAt;
            transaction.ExpiryDate = paidAt.AddDays(package.DurationDays);
            transaction.Amount = package.Price;
            transaction.RemainingJobPosts = package.JobPostLimit;
            transaction.RemainingCvViews = package.CvViewLimit;

            _context.JobTransactions.Update(transaction);
            await _context.SaveChangesAsync();

            // Reload transaction với đầy đủ thông tin
            var updatedTransaction = await _context.JobTransactions
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.IdTransaction == transaction.IdTransaction);

            if (updatedTransaction == null)
            {
                _logger.LogError("Không tìm thấy transaction sau khi lưu: {TransactionId}", transaction.IdTransaction);
                return Ok(new PayOsWebhookResponse { Code = "00", Desc = "Success" });
            }

            // Gửi thông báo thanh toán thành công
            await SendPaymentSuccessNotificationAsync(updatedTransaction.IdUser, package, updatedTransaction.IdTransaction);

            // Tự động gửi hóa đơn qua email
            _logger.LogInformation("Bắt đầu gửi hóa đơn cho transaction {TransactionId}", updatedTransaction.IdTransaction);
            await SendInvoiceEmailAsync(updatedTransaction, package);

            return Ok(new PayOsWebhookResponse { Code = "00", Desc = "Success" });
        }

        private async Task EnsurePendingTransactionAsync(long orderCode, string idUser, SubscriptionPackage package)
        {
            var key = orderCode.ToString(CultureInfo.InvariantCulture);
            var existing = await _context.JobTransactions.FindAsync(key);
            if (existing != null)
            {
                existing.IdUser = idUser;
                existing.IdPackage = package.IdPackage;
                existing.Amount = package.Price;
                existing.PaymentMethod = "PAYOS";
                existing.Status = "Pending";
                existing.TransactionDate = DateTime.Now;
                existing.StartDate = existing.TransactionDate;
                existing.ExpiryDate = existing.TransactionDate;
                existing.RemainingJobPosts = 0;
                existing.RemainingCvViews = 0;
                _context.JobTransactions.Update(existing);
            }
            else
            {
                var now = DateTime.Now;
                var transaction = new JobTransaction
                {
                    IdTransaction = key,
                    IdUser = idUser,
                    IdPackage = package.IdPackage,
                    Amount = package.Price,
                    PaymentMethod = "PAYOS",
                    TransactionDate = now,
                    Status = "Pending",
                    StartDate = now,
                    ExpiryDate = now,
                    RemainingJobPosts = 0,
                    RemainingCvViews = 0
                };
                _context.JobTransactions.Add(transaction);
            }

            await _context.SaveChangesAsync();
        }

        private async Task<long> GenerateOrderCodeAsync()
        {
            const int maxAttempts = 5;
            for (var i = 0; i < maxAttempts; i++)
            {
                var candidate = GenerateOrderCode();
                var exists = await _context.JobTransactions.AnyAsync(t => t.IdTransaction == candidate.ToString(CultureInfo.InvariantCulture));
                if (!exists)
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Không thể tạo orderCode PayOS duy nhất.");
        }

        private static long GenerateOrderCode()
        {
            var unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var buffer = $"{unixMs}{Random.Shared.Next(100, 999)}";
            return long.Parse(buffer, CultureInfo.InvariantCulture);
        }

        private static DateTime ParseTransactionTime(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return DateTime.Now;
            }

            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsed))
            {
                return parsed;
            }

            if (DateTime.TryParse(raw, CultureInfo.GetCultureInfo("vi-VN"), DateTimeStyles.AssumeLocal, out parsed))
            {
                return parsed;
            }

            return DateTime.Now;
        }

        private static string BuildDescription(SubscriptionPackage package, string? overrideDescription)
        {
            var final = string.IsNullOrWhiteSpace(overrideDescription)
                ? $"JC{package.IdPackage}"
                : overrideDescription.Trim();

            // PayOS yêu cầu mô tả <= 25 ký tự, bỏ dấu để tránh ký tự lạ.
            var normalized = final.Length > 25 ? final[..25] : final;
            return RemoveDiacritics(normalized);
        }

        private static string RemoveDiacritics(string input)
        {
            var normalized = input.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();
            foreach (var c in normalized)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private async Task SendPaymentSuccessNotificationAsync(string userId, SubscriptionPackage package, string transactionId)
        {
            try
            {
                var notification = new Notification
                {
                    IdNotification = Guid.NewGuid().ToString(),
                    IdUser = userId,
                    Title = $"Thanh toán thành công - Gói {package.PackageName}",
                    Type = "Việc làm mới",
                    DateTime = DateTime.Now,
                    Status = "Đã gửi",
                    ActionUrl = $"/Service/Details?id={transactionId}",
                    CreatedAt = DateTime.Now,
                    IsRead = 0
                };

                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync();

                // Gửi push notification
                var pushData = new Dictionary<string, string>
                {
                    ["type"] = "payment_success",
                    ["notificationId"] = notification.IdNotification,
                    ["transactionId"] = transactionId
                };
                if (!string.IsNullOrWhiteSpace(notification.ActionUrl))
                    pushData["actionUrl"] = notification.ActionUrl;

                await _pushNotificationService.SendPushNotificationToUserAsync(
                    userId,
                    notification.Title,
                    $"Bạn đã thanh toán thành công gói {package.PackageName} với số tiền {package.Price:N0} VND",
                    pushData);

                _logger.LogInformation("Đã gửi thông báo thanh toán thành công cho user {UserId}, transaction {TransactionId}", userId, transactionId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi gửi thông báo thanh toán thành công cho user {UserId}, transaction {TransactionId}", userId, transactionId);
            }
        }

        private async Task SendInvoiceEmailAsync(JobTransaction transaction, SubscriptionPackage package)
        {
            try
            {
                _logger.LogInformation("SendInvoiceEmailAsync: Bắt đầu xử lý gửi hóa đơn cho transaction {TransactionId}", transaction.IdTransaction);
                
                // Lấy thông tin user - ưu tiên từ navigation property nếu có
                var user = transaction.User ?? await _context.Users.FindAsync(transaction.IdUser);
                
                if (user == null)
                {
                    _logger.LogError("Không tìm thấy user {UserId} để gửi hóa đơn cho transaction {TransactionId}", transaction.IdUser, transaction.IdTransaction);
                    return;
                }

                if (string.IsNullOrEmpty(user.Email))
                {
                    _logger.LogWarning("User {UserId} không có email để gửi hóa đơn cho transaction {TransactionId}", transaction.IdUser, transaction.IdTransaction);
                    return;
                }

                _logger.LogInformation("Tìm thấy user {UserId} với email {Email} cho transaction {TransactionId}", user.IdUser, user.Email, transaction.IdTransaction);

                // Tạo PDF hóa đơn
                _logger.LogInformation("Đang tạo PDF hóa đơn cho transaction {TransactionId}", transaction.IdTransaction);
                var pdfBytes = await _invoiceService.GenerateInvoicePdfAsync(transaction, user, package);
                _logger.LogInformation("Đã tạo PDF hóa đơn thành công, kích thước: {Size} bytes cho transaction {TransactionId}", pdfBytes.Length, transaction.IdTransaction);

                // Tạo thông tin hóa đơn
                var invoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{transaction.IdTransaction.Substring(0, Math.Min(8, transaction.IdTransaction.Length)).ToUpper()}";
                var companyName = "UniJobs";
                var companyEmail = "support@unijobs.com";
                var companyPhone = "(028) 1234 5678";

                // Email content
                var emailSubject = $"Hóa đơn {invoiceNumber} - {companyName}";
                var emailBody = $@"
                    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #0066cc;'>Kính gửi {user.UserName ?? "Quý khách"},</h2>
                        <p>Cảm ơn quý khách đã sử dụng dịch vụ của {companyName}!</p>
                        <p>Chúng tôi gửi kèm hóa đơn cho giao dịch của quý khách:</p>
                        <div style='background: #f5f5f5; padding: 15px; border-radius: 5px; margin: 20px 0;'>
                            <p><strong>Mã hóa đơn:</strong> {invoiceNumber}</p>
                            <p><strong>Mã giao dịch:</strong> {transaction.IdTransaction}</p>
                            <p><strong>Gói dịch vụ:</strong> {package.PackageName}</p>
                            <p><strong>Số tiền:</strong> {transaction.Amount.ToString("#,###")} ₫</p>
                            <p><strong>Phương thức thanh toán:</strong> {transaction.PaymentMethod ?? "PAYOS"}</p>
                        </div>
                        <p>Vui lòng xem chi tiết trong file PDF đính kèm.</p>
                        <p>Mọi thắc mắc vui lòng liên hệ: {companyEmail} hoặc {companyPhone}</p>
                        <p style='margin-top: 30px;'>Trân trọng,<br><strong>{companyName}</strong></p>
                    </div>";

                // Send email with PDF attachment
                var invoiceFileName = $"HoaDon_{invoiceNumber}.pdf";
                var emailSent = await _emailService.SendInvoiceEmailAsync(
                    user.Email,
                    user.UserName ?? "Khách hàng",
                    emailSubject,
                    emailBody,
                    pdfBytes,
                    invoiceFileName
                );

                if (emailSent)
                {
                    _logger.LogInformation("Đã gửi hóa đơn thành công đến {Email} cho giao dịch {TransactionId}", user.Email, transaction.IdTransaction);
                }
                else
                {
                    _logger.LogWarning("Không thể gửi hóa đơn đến {Email} cho giao dịch {TransactionId}", user.Email, transaction.IdTransaction);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi gửi hóa đơn cho giao dịch {TransactionId}. Chi tiết: {Message}. StackTrace: {StackTrace}", 
                    transaction.IdTransaction, ex.Message, ex.StackTrace);
            }
        }

        private async Task SendPaymentFailureNotificationAsync(string userId, string packageId, string paymentMethod)
        {
            try
            {
                var package = await _context.SubscriptionPackages.FindAsync(packageId);
                var packageName = package?.PackageName ?? "dịch vụ";

                var notification = new Notification
                {
                    IdNotification = Guid.NewGuid().ToString(),
                    IdUser = userId,
                    Title = $"Thanh toán thất bại - Gói {packageName}",
                    Type = "Việc làm mới",
                    DateTime = DateTime.Now,
                    Status = "Đã gửi",
                    ActionUrl = "/Service/Create",
                    CreatedAt = DateTime.Now,
                    IsRead = 0
                };

                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync();

                // Gửi push notification
                var pushData = new Dictionary<string, string>
                {
                    ["type"] = "payment_failure",
                    ["notificationId"] = notification.IdNotification
                };
                if (!string.IsNullOrWhiteSpace(notification.ActionUrl))
                    pushData["actionUrl"] = notification.ActionUrl;

                await _pushNotificationService.SendPushNotificationToUserAsync(
                    userId,
                    notification.Title,
                    $"Thanh toán gói {packageName} qua {paymentMethod} đã thất bại. Vui lòng thử lại.",
                    pushData);

                _logger.LogInformation("Đã gửi thông báo thanh toán thất bại cho user {UserId}, package {PackageId}", userId, packageId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi gửi thông báo thanh toán thất bại cho user {UserId}, package {PackageId}", userId, packageId);
            }
        }
    }
}
