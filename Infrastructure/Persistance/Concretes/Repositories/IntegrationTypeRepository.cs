using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationTypeRepository : Repository<IntegrationType>, IIntegrationTypeRepository
    {
        public IntegrationTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
