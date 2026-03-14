using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiModelRepository : Repository<AiModel>, IAiModelRepository
    {
        public AiModelRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
