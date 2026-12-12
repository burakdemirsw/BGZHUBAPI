using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PushSubscriptionRepository : Repository<PushSubscription>, IPushSubscriptionRepository
    {
        public PushSubscriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
