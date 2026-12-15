using Application.Repositories;
using OrderTracking.Domain.Entities;

namespace OrderTracking.Application.Repositories
{
    public interface IOrderTrackingUsageEventRepository : IRepository<OrderTrackingUsageEvent>
    {
    }
}
