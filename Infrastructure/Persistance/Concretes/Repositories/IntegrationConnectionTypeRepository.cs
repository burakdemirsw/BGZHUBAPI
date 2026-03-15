using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationConnectionTypeRepository : Repository<IntegrationConnectionType>, IIntegrationConnectionTypeRepository
    {
        public IntegrationConnectionTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
