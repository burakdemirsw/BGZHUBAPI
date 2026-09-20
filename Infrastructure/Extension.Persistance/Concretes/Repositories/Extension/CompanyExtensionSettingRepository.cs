using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class CompanyExtensionSettingRepository : Repository<CompanyExtensionSetting>, ICompanyExtensionSettingRepository
    {
        public CompanyExtensionSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
