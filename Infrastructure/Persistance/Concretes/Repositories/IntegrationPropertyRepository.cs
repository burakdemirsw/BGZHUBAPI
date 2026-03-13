using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationPropertyRepository : Repository<IntegrationProperty>, IIntegrationPropertyRepository
    {
        public IntegrationPropertyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
