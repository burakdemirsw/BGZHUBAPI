using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ItemPriceTypeRepository : Repository<ItemPriceType>, IItemPriceTypeRepository
    {
        public ItemPriceTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
