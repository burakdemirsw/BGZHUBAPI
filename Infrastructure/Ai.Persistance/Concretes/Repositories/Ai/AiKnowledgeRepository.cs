using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiKnowledgeRepository : Repository<AiKnowledge>, IAiKnowledgeRepository
    {
        public AiKnowledgeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
