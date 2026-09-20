using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class PromptTypeRepository : Repository<PromptType>, IPromptTypeRepository
    {
        public PromptTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
