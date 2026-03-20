using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class IntegrationCustomerRepository : Repository<IntegrationCustomer>, IIntegrationCustomerRepository
{
    public IntegrationCustomerRepository(AIMessageDbContext context) : base(context)
    {
    }
}
