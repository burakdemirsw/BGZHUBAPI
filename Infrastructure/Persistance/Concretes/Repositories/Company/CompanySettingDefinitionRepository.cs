using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CompanySettingDefinitionRepository : Repository<CompanySettingDefinition>, ICompanySettingDefinitionRepository
    {
        public CompanySettingDefinitionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
