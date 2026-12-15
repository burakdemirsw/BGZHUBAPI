using OrderTracking.Application.Repositories;
using OrderTracking.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Repositories
{
    public class OrderTrackingLinkRepository : Repository<OrderTrackingLink>, IOrderTrackingLinkRepository
    {
        public OrderTrackingLinkRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
