using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories
{
    /// <summary>Değiştirilen bildirim (webhook) şifreleri (dbo.CompanyExtensionWebhookOldPasswords).</summary>
    public interface ICompanyExtensionWebhookOldPasswordRepository : IRepository<CompanyExtensionWebhookOldPassword>
    {
    }
}
