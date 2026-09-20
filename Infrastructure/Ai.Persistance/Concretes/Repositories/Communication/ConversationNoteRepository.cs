using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationNoteRepository : Repository<ConversationNote>, IConversationNoteRepository
    {
        public ConversationNoteRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
