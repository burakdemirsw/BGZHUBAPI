using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class PromptAiAssistantRepository : Repository<PromptAiAssistant>, IPromptAiAssistantRepository
    {
        public PromptAiAssistantRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
