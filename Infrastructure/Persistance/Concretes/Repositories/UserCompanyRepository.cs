using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class UserCompanyRepository : Repository<UserCompany>, IUserCompanyRepository
    {
        public UserCompanyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
