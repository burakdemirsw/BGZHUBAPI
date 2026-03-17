using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class OrderPaymentRepository : Repository<OrderPayment>, IOrderPaymentRepository
    {
        public OrderPaymentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
