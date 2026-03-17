using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CustomerDescriptionRepository : Repository<CustomerDescription>, ICustomerDescriptionRepository
    {
        public CustomerDescriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
