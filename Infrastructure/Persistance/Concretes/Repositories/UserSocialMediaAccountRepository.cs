using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserSocialMediaAccountRepository : Repository<UserSocialMediaAccount>, IUserSocialMediaAccountRepository
    {
        public UserSocialMediaAccountRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
