using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class CompanyExtensionWebhookOldPasswordRepository : Repository<CompanyExtensionWebhookOldPassword>, ICompanyExtensionWebhookOldPasswordRepository
    {
        public CompanyExtensionWebhookOldPasswordRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
