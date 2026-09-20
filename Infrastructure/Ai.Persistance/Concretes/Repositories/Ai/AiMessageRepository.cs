using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiMessageRepository : Repository<AiMessage>, IAiMessageRepository
    {
        public AiMessageRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
