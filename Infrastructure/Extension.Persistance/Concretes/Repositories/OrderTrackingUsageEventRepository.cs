using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class OrderTrackingUsageEventRepository : Repository<OrderTrackingUsageEvent>, IOrderTrackingUsageEventRepository
    {
        public OrderTrackingUsageEventRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
