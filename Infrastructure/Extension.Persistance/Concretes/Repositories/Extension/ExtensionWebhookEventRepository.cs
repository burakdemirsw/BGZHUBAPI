using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionWebhookEventRepository : Repository<ExtensionWebhookEvent>, IExtensionWebhookEventRepository
    {
        public ExtensionWebhookEventRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
