using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationRepository : Repository<Integration>, IIntegrationRepository
    {
        public IntegrationRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
