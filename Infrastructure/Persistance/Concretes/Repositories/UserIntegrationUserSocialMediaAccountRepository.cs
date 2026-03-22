using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserIntegrationUserSocialMediaAccountRepository : Repository<UserIntegrationUserSocialMediaAccount>, IUserIntegrationUserSocialMediaAccountRepository
    {
        public UserIntegrationUserSocialMediaAccountRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
