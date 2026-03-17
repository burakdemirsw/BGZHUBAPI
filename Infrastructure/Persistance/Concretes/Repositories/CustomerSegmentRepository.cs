using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CustomerSegmentRepository : Repository<CustomerSegment>, ICustomerSegmentRepository
    {
        public CustomerSegmentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
