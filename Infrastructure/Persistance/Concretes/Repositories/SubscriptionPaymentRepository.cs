using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SubscriptionPaymentRepository : Repository<SubscriptionPayment>, ISubscriptionPaymentRepository
    {
        public SubscriptionPaymentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
