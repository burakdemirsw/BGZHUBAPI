using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserRequestMessageRepository : Repository<UserRequestMessage>, IUserRequestMessageRepository
    {
        public UserRequestMessageRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
