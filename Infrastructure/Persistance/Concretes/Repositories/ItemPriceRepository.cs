using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ItemPriceRepository : Repository<ItemPrice>, IItemPriceRepository
    {
        public ItemPriceRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
