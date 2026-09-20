using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiAssistantRepository : Repository<AiAssistant>, IAiAssistantRepository
    {
        public AiAssistantRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
