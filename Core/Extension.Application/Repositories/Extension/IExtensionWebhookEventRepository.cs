using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories
{
    /// <summary>Eklentilerden gelen bildirimlerin kaydı (dbo.ExtensionWebhookEvents).</summary>
    public interface IExtensionWebhookEventRepository : IRepository<ExtensionWebhookEvent>
    {
    }
}
