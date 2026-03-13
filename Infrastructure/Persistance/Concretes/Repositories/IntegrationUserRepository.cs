using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationUserRepository : Repository<IntegrationUser>, IIntegrationUserRepository
    {
        public IntegrationUserRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
