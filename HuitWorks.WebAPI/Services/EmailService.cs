using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Configuration;

namespace HuitWorks.WebAPI.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> SendInvoiceEmailAsync(string toEmail, string toName, string subject, string body, byte[] pdfAttachment, string invoiceFileName)
        {
            try
            {
                _logger.LogInformation("SendInvoiceEmailAsync: Bắt đầu gửi email đến {Email}", toEmail);
                
                var smtpConfig = _configuration.GetSection("Smtp");
                var smtpServer = smtpConfig["Host"];
                var smtpPort = int.Parse(smtpConfig["Port"] ?? "587");
                var smtpUsername = smtpConfig["Username"];
                var smtpPassword = smtpConfig["Password"];
                var fromEmail = smtpConfig["From"];
                var fromName = "HuitWorks";

                _logger.LogInformation("SMTP Config: Server={Server}, Port={Port}, Username={Username}, From={From}", 
                    smtpServer, smtpPort, smtpUsername, fromEmail);

                if (string.IsNullOrEmpty(smtpServer) || string.IsNullOrEmpty(smtpUsername) || string.IsNullOrEmpty(smtpPassword))
                {
                    _logger.LogError("Email configuration is missing: Server={Server}, Username={Username}, Password={HasPassword}", 
                        smtpServer, smtpUsername, !string.IsNullOrEmpty(smtpPassword));
                    return false;
                }

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(fromName, fromEmail));
                message.To.Add(new MailboxAddress(toName, toEmail));
                message.Subject = subject;

                var bodyBuilder = new BodyBuilder
                {
                    HtmlBody = body
                };

                // Attach PDF invoice
                if (pdfAttachment != null && pdfAttachment.Length > 0)
                {
                    bodyBuilder.Attachments.Add(invoiceFileName, pdfAttachment, ContentType.Parse("application/pdf"));
                }

                message.Body = bodyBuilder.ToMessageBody();

                _logger.LogInformation("Đang kết nối SMTP server {Server}:{Port}", smtpServer, smtpPort);
                using (var client = new SmtpClient())
                {
                    await client.ConnectAsync(smtpServer, smtpPort, SecureSocketOptions.StartTls);
                    _logger.LogInformation("Đã kết nối SMTP server thành công");
                    
                    await client.AuthenticateAsync(smtpUsername, smtpPassword);
                    _logger.LogInformation("Đã xác thực SMTP thành công");
                    
                    await client.SendAsync(message);
                    _logger.LogInformation("Đã gửi email thành công");
                    
                    await client.DisconnectAsync(true);
                    _logger.LogInformation("Đã ngắt kết nối SMTP");
                }

                _logger.LogInformation("Invoice email sent successfully to {Email}", toEmail);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending invoice email to {Email}. Message: {Message}. StackTrace: {StackTrace}", 
                    toEmail, ex.Message, ex.StackTrace);
                return false;
            }
        }
    }
}

