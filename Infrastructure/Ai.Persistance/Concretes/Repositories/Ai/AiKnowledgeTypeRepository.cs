using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiKnowledgeTypeRepository : Repository<AiKnowledgeType>, IAiKnowledgeTypeRepository
    {
        public AiKnowledgeTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
