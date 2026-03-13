using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class RoleRepository : Repository<Role>, IRoleRepository
    {
        public RoleRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
