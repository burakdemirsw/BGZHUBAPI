using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class PushServerKeyRepository : Repository<PushServerKey>, IPushServerKeyRepository
    {
        public PushServerKeyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
