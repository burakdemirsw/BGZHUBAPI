using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class KnowledgeBaseEntryRepository : Repository<KnowledgeBaseEntry>, IKnowledgeBaseEntryRepository
    {
        public KnowledgeBaseEntryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
