using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiModelRepository : Repository<AiModel>, IAiModelRepository
    {
        public AiModelRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
