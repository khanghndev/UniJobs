namespace HuitWorks.WebAPI.Services
{
    public interface IEmailService
    {
        Task<bool> SendInvoiceEmailAsync(string toEmail, string toName, string subject, string body, byte[] pdfAttachment, string invoiceFileName);
    }
}

