using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserPasswordResetCodeRepository : Repository<UserPasswordResetCode>, IUserPasswordResetCodeRepository
    {
        public UserPasswordResetCodeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
