using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationTypeRepository : Repository<ConversationType>, IConversationTypeRepository
    {
        public ConversationTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
