using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationListRepository : Repository<ConversationList>, IConversationListRepository
    {
        public ConversationListRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
