using Application.Repositories;
using Ai.Domain.Entities;
using Ai.Application.Repositories;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class ConversationSegmentRepository : Repository<ConversationSegment>, IConversationSegmentRepository
    {
        public ConversationSegmentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
