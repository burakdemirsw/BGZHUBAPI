using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class OrderTrackingLinkRepository : Repository<OrderTrackingLink>, IOrderTrackingLinkRepository
    {
        public OrderTrackingLinkRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
