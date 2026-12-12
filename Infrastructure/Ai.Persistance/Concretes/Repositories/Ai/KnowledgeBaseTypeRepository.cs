using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class KnowledgeBaseTypeRepository : Repository<KnowledgeBaseType>, IKnowledgeBaseTypeRepository
    {
        public KnowledgeBaseTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
