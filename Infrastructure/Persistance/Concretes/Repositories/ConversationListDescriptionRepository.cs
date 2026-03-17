using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationListDescriptionRepository : Repository<ConversationListDescription>, IConversationListDescriptionRepository
    {
        public ConversationListDescriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
