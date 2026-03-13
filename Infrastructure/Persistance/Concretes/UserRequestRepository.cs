using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class UserRequestRepository : Repository<UserRequest>, IUserRequestRepository
    {
        public UserRequestRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
