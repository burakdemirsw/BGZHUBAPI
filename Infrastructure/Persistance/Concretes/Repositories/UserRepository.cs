using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class UserRepository : Repository<User>, IUserRepository
    {
        public UserRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
