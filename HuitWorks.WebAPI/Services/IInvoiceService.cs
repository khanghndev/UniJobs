using HuitWorks.WebAPI.Models;

namespace HuitWorks.WebAPI.Services
{
    public interface IInvoiceService
    {
        Task<byte[]> GenerateInvoicePdfAsync(JobTransaction transaction, User user, SubscriptionPackage package);
    }
}

