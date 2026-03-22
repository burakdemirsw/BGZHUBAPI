using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SubscriptionUsageRepository : Repository<SubscriptionUsage>, ISubscriptionUsageRepository
    {
        public SubscriptionUsageRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
