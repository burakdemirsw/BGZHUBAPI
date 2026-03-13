using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class TeamSettingRepository : Repository<TeamSetting>, ITeamSettingRepository
    {
        public TeamSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
