using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiMessageRepository : Repository<AiMessage>, IAiMessageRepository
    {
        public AiMessageRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
