using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PromptRepository : Repository<Prompt>, IPromptRepository
    {
        public PromptRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
