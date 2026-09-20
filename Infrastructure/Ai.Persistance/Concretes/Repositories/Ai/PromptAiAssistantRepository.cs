using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PromptAiAssistantRepository : Repository<PromptAiAssistant>, IPromptAiAssistantRepository
    {
        public PromptAiAssistantRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
