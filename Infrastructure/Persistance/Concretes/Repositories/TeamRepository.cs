using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class TeamRepository : Repository<Team>, ITeamRepository
    {
        public TeamRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
