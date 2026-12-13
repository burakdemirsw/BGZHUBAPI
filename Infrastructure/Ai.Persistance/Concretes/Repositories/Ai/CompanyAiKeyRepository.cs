using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class CompanyAiKeyRepository : Repository<CompanyAiKey>, ICompanyAiKeyRepository
    {
        public CompanyAiKeyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
