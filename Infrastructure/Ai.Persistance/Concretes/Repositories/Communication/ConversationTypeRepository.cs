using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class ConversationTypeRepository : Repository<ConversationType>, IConversationTypeRepository
    {
        public ConversationTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
