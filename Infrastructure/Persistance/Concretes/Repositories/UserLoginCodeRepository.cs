using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserLoginCodeRepository : Repository<UserLoginCode>, IUserLoginCodeRepository
    {
        public UserLoginCodeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
