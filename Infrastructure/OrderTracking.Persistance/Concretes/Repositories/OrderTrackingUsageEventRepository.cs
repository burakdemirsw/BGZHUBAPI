using OrderTracking.Application.Repositories;
using OrderTracking.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Repositories
{
    public class OrderTrackingUsageEventRepository : Repository<OrderTrackingUsageEvent>, IOrderTrackingUsageEventRepository
    {
        public OrderTrackingUsageEventRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
