using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserSocialMediaAccountPropertyRepository : Repository<UserSocialMediaAccountProperty>, IUserSocialMediaAccountPropertyRepository
    {
        public UserSocialMediaAccountPropertyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
