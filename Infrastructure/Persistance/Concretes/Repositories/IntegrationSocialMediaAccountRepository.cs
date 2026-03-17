using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class IntegrationSocialMediaAccountRepository : Repository<IntegrationSocialMediaAccount>, IIntegrationSocialMediaAccountRepository
    {
        public IntegrationSocialMediaAccountRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
