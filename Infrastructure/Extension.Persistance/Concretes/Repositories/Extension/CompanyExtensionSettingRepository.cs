using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanyExtensionSettingRepository : Repository<CompanyExtensionSetting>, ICompanyExtensionSettingRepository
    {
        public CompanyExtensionSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
