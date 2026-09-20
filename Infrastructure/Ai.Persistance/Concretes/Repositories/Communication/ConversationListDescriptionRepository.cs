using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class ConversationListDescriptionRepository : Repository<ConversationListDescription>, IConversationListDescriptionRepository
    {
        public ConversationListDescriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
