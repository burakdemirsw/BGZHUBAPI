using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories
{
    /// <summary>Eklenti bağlantılarının bildirim (webhook) kimlikleri (dbo.CompanyExtensionWebhooks).</summary>
    public interface ICompanyExtensionWebhookRepository : IRepository<CompanyExtensionWebhook>
    {
    }
}
