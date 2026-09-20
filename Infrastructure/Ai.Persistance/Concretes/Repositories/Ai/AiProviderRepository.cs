using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiProviderRepository : Repository<AiProvider>, IAiProviderRepository
    {
        public AiProviderRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
