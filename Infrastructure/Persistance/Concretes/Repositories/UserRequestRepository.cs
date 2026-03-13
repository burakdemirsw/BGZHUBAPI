using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserRequestRepository : Repository<UserRequest>, IUserRequestRepository
    {
        public UserRequestRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
