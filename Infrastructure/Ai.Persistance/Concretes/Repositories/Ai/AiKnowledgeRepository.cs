using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiKnowledgeRepository : Repository<AiKnowledge>, IAiKnowledgeRepository
    {
        public AiKnowledgeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
