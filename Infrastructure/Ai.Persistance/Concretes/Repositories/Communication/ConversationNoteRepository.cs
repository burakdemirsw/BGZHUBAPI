using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class ConversationNoteRepository : Repository<ConversationNote>, IConversationNoteRepository
    {
        public ConversationNoteRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
