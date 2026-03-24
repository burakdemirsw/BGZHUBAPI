using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class RegisterInvitationRepository : Repository<RegisterInvitation>, IRegisterInvitationRepository
    {
        public RegisterInvitationRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
