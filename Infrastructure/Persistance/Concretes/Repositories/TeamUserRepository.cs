using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class TeamUserRepository : Repository<TeamUser>, ITeamUserRepository
    {
        public TeamUserRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
