using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiAssistantRepository : Repository<AiAssistant>, IAiAssistantRepository
    {
        public AiAssistantRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
