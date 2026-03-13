using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ItemDescriptionRepository : Repository<ItemDescription>, IItemDescriptionRepository
    {
        public ItemDescriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
