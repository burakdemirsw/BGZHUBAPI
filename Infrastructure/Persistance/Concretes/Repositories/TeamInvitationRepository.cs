using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class TeamInvitationRepository : Repository<TeamInvitation>, ITeamInvitationRepository
    {
        public TeamInvitationRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
