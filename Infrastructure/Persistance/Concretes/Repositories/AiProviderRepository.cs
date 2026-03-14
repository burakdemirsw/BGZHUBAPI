using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiProviderRepository : Repository<AiProvider>, IAiProviderRepository
    {
        public AiProviderRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
