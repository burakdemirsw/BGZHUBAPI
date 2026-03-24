using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanySettingRepository : Repository<CompanySetting>, ICompanySettingRepository
    {
        public CompanySettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
