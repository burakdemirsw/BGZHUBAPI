using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class CompanyExtensionWebhookRepository : Repository<CompanyExtensionWebhook>, ICompanyExtensionWebhookRepository
    {
        public CompanyExtensionWebhookRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
