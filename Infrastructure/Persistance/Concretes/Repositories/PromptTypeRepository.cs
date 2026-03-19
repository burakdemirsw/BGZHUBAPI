using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PromptTypeRepository : Repository<PromptType>, IPromptTypeRepository
    {
        public PromptTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
