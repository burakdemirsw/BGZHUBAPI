using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationTagRepository : Repository<ConversationTag>, IConversationTagRepository
    {
        public ConversationTagRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
