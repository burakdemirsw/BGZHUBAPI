using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class DeployNotifyEmailRepository : Repository<DeployNotifyEmail>, IDeployNotifyEmailRepository
    {
        public DeployNotifyEmailRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
