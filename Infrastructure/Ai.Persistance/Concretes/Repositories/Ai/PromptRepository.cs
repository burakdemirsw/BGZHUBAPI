using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class PromptRepository : Repository<Prompt>, IPromptRepository
    {
        public PromptRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
