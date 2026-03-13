using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class ItemRepository : Repository<Item>, IItemRepository
    {
        public ItemRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
