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
    public class MomoController : ControllerBase
    {
        private readonly JobConnectDbContext _context;
        private readonly IMomoService _momoService;
        private readonly MomoSettings _settings;
        private readonly ILogger<MomoController> _logger;
        private readonly IPushNotificationService _pushNotificationService;

        public MomoController(
            JobConnectDbContext context,
            IMomoService momoService,
            IOptions<MomoSettings> momoOptions,
            ILogger<MomoController> logger,
            IPushNotificationService pushNotificationService)
        {
            _context = context;
            _momoService = momoService;
            _settings = momoOptions.Value;
            _logger = logger;
            _pushNotificationService = pushNotificationService;
        }

        [HttpPost("create-payment")]
        public async Task<ActionResult<CreateMomoPaymentResponse>> CreatePayment([FromBody] CreateMomoPaymentRequest request)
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
                return NotFound(new { message = "Gói dịch vụ không tồn tại hoặc đã khoá." });
            }

            var orderId = await GenerateOrderIdAsync();
            var requestId = $"{orderId}{Random.Shared.Next(100, 999)}";
            var metaPayload = $"{request.IdUser}|{package.IdPackage}";
            var metadata = Convert.ToBase64String(Encoding.UTF8.GetBytes(metaPayload));
            var orderInfo = string.IsNullOrWhiteSpace(request.OrderInfo)
                ? $"Thanh toán gói {package.PackageName}"
                : request.OrderInfo!;

            var createResult = await _momoService.CreatePaymentAsync(
                new MomoPaymentRequest(
                    orderId,
                    requestId,
                    package.Price,
                    orderInfo,
                    metadata,
                    request.ReturnUrl,
                    request.IpnUrl,
                    request.Lang,
                    null),
                HttpContext.RequestAborted);

            if (!createResult.IsSuccess)
            {
                return StatusCode(502, new
                {
                    message = "Không thể khởi tạo thanh toán MoMo.",
                    createResult.ResultCode,
                    createResult.Message
                });
            }

            return Ok(new CreateMomoPaymentResponse
            {
                PayUrl = createResult.PayUrl ?? string.Empty,
                Deeplink = createResult.Deeplink,
                QrCodeUrl = createResult.QrCodeUrl,
                OrderId = createResult.OrderId ?? orderId,
                RequestId = createResult.RequestId ?? requestId
            });
        }

        [HttpGet("return")]
        public ActionResult<MomoReturnDto> HandleReturn([FromQuery] MomoCallbackRequest callbackRequest)
        {
            var callback = ToCallbackData(callbackRequest);
            var isValid = _momoService.ValidateSignature(callback);
            var isSuccess = isValid && callback.ResultCode == 0;

            var message = !isValid
                ? "Chữ ký không hợp lệ."
                : isSuccess
                    ? "Thanh toán thành công."
                    : string.IsNullOrWhiteSpace(callbackRequest.Message)
                        ? "Thanh toán thất bại."
                        : callbackRequest.Message!;

            return Ok(new MomoReturnDto
            {
                IsSuccess = isSuccess,
                ResultCode = callback.ResultCode,
                Message = message,
                OrderId = callback.OrderId,
                RequestId = callback.RequestId
            });
        }

        [HttpPost("ipn")]
        public async Task<ActionResult<MomoIpnResponse>> HandleIpn([FromBody] MomoCallbackRequest callbackRequest)
        {
            var callback = ToCallbackData(callbackRequest);

            if (!_momoService.ValidateSignature(callback))
            {
                _logger.LogWarning("MoMo IPN có chữ ký không hợp lệ cho orderId {OrderId}", callback.OrderId);
                return new MomoIpnResponse { ResultCode = -1, Message = "Invalid signature" };
            }

            if (!string.Equals(callback.PartnerCode, _settings.PartnerCode, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("MoMo IPN partnerCode không khớp: {PartnerCode}", callback.PartnerCode);
                return new MomoIpnResponse { ResultCode = -1, Message = "Invalid partnerCode" };
            }

            if (callback.ResultCode != 0)
            {
                _logger.LogWarning("Giao dịch MoMo thất bại orderId {OrderId} với resultCode {ResultCode}", callback.OrderId, callback.ResultCode);
                
                // Gửi thông báo thất bại nếu có thể lấy thông tin user và package
                if (TryDecodeMetadata(callback.ExtraData, out var failedUserId, out var failedPackageId))
                {
                    await SendPaymentFailureNotificationAsync(failedUserId, failedPackageId, "MoMo");
                }
                
                return new MomoIpnResponse { ResultCode = 0, Message = "Received non-success result." };
            }

            if (!TryDecodeMetadata(callback.ExtraData, out var idUser, out var idPackage))
            {
                _logger.LogWarning("Không giải mã được metadata MoMo cho orderId {OrderId}", callback.OrderId);
                return new MomoIpnResponse { ResultCode = -2, Message = "Invalid metadata" };
            }

            var package = await _context.SubscriptionPackages.FirstOrDefaultAsync(p => p.IdPackage == idPackage);
            if (package == null)
            {
                return new MomoIpnResponse { ResultCode = -3, Message = "Package not found" };
            }

            var userExists = await _context.Users.AnyAsync(u => u.IdUser == idUser);
            if (!userExists)
            {
                return new MomoIpnResponse { ResultCode = -4, Message = "User not found" };
            }

            var expectedAmount = (long)Math.Round(package.Price, MidpointRounding.AwayFromZero);
            if (expectedAmount != callback.Amount)
            {
                _logger.LogWarning(
                    "Số tiền thanh toán MoMo không khớp cho orderId {OrderId}. expected {Expected}, actual {Actual}",
                    callback.OrderId,
                    expectedAmount,
                    callback.Amount);
                return new MomoIpnResponse { ResultCode = -5, Message = "Invalid amount" };
            }

            var transactionDate = ResolveTransactionDate(callback.ResponseTime);
            var existing = await _context.JobTransactions.FindAsync(callback.OrderId);
            if (existing != null)
            {
                if (!string.Equals(existing.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                {
                    existing.Status = "Completed";
                    existing.PaymentMethod = "MOMO";
                    existing.TransactionDate = transactionDate;
                    existing.StartDate = transactionDate;
                    existing.ExpiryDate = transactionDate.AddDays(package.DurationDays);
                    existing.RemainingJobPosts = package.JobPostLimit;
                    existing.RemainingCvViews = package.CvViewLimit;
                    existing.Amount = package.Price;
                    await _context.SaveChangesAsync();
                    
                    // Gửi thông báo thanh toán thành công
                    await SendPaymentSuccessNotificationAsync(existing.IdUser, package, existing.IdTransaction);
                }

                return new MomoIpnResponse { ResultCode = 0, Message = "Thành công" };
            }

            var transaction = new JobTransaction
            {
                IdTransaction = callback.OrderId,
                IdUser = idUser,
                IdPackage = idPackage,
                Amount = package.Price,
                PaymentMethod = "MOMO",
                TransactionDate = transactionDate,
                Status = "Completed",
                StartDate = transactionDate,
                ExpiryDate = transactionDate.AddDays(package.DurationDays),
                RemainingJobPosts = package.JobPostLimit,
                RemainingCvViews = package.CvViewLimit
            };

            _context.JobTransactions.Add(transaction);
            await _context.SaveChangesAsync();

            // Gửi thông báo thanh toán thành công
            await SendPaymentSuccessNotificationAsync(transaction.IdUser, package, transaction.IdTransaction);

            return new MomoIpnResponse { ResultCode = 0, Message = "Thành công" };
        }

        private async Task<string> GenerateOrderIdAsync()
        {
            const int maxAttempts = 5;
            for (var i = 0; i < maxAttempts; i++)
            {
                var candidate = GenerateOrderId();
                var exists = await _context.JobTransactions.AnyAsync(t => t.IdTransaction == candidate);
                if (!exists)
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Không thể tạo mã giao dịch MoMo duy nhất.");
        }

        private static string GenerateOrderId()
        {
            return $"MOMO{DateTime.UtcNow:yyyyMMddHHmmss}{Random.Shared.Next(1000, 9999)}";
        }

        private static MomoCallbackData ToCallbackData(MomoCallbackRequest request)
        {
            return new MomoCallbackData(
                request.PartnerCode ?? string.Empty,
                request.OrderId ?? string.Empty,
                request.RequestId ?? string.Empty,
                request.Amount,
                request.OrderInfo ?? string.Empty,
                request.OrderType ?? string.Empty,
                request.TransId,
                request.ResultCode,
                request.Message ?? string.Empty,
                request.PayType ?? string.Empty,
                request.ResponseTime,
                request.ExtraData ?? string.Empty,
                request.Signature ?? string.Empty);
        }

        private static bool TryDecodeMetadata(string? metadata, out string idUser, out string idPackage)
        {
            idUser = string.Empty;
            idPackage = string.Empty;
            if (string.IsNullOrWhiteSpace(metadata))
            {
                return false;
            }

            try
            {
                var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(metadata));
                var parts = decoded.Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    idUser = parts[0];
                    idPackage = parts[1];
                    return true;
                }
            }
            catch (FormatException)
            {
                return false;
            }

            return false;
        }

        private static DateTime ResolveTransactionDate(long responseTime)
        {
            if (responseTime <= 0)
            {
                return DateTime.UtcNow;
            }

            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(responseTime).LocalDateTime;
            }
            catch (ArgumentOutOfRangeException)
            {
                return DateTime.UtcNow;
            }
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
