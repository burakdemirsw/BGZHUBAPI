using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanySettingCategoryRepository : Repository<CompanySettingCategory>, ICompanySettingCategoryRepository
    {
        public CompanySettingCategoryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
