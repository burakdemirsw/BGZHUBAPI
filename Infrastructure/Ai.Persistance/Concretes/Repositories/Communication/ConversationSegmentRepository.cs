using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationSegmentRepository : Repository<ConversationSegment>, IConversationSegmentRepository
    {
        public ConversationSegmentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
