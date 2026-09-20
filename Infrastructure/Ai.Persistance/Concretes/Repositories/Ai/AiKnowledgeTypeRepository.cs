using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiKnowledgeTypeRepository : Repository<AiKnowledgeType>, IAiKnowledgeTypeRepository
    {
        public AiKnowledgeTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
