using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class ConversationListRepository : Repository<ConversationList>, IConversationListRepository
    {
        public ConversationListRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
