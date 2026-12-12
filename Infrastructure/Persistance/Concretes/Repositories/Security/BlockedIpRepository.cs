using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class BlockedIpRepository : Repository<BlockedIp>, IBlockedIpRepository
    {
        public BlockedIpRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
