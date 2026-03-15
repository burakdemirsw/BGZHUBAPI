using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationConnectionRepository : Repository<IntegrationConnection>, IIntegrationConnectionRepository
    {
        public IntegrationConnectionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
