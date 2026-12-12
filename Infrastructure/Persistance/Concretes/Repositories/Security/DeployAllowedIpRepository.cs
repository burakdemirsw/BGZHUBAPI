using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class DeployAllowedIpRepository : Repository<DeployAllowedIp>, IDeployAllowedIpRepository
    {
        public DeployAllowedIpRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
