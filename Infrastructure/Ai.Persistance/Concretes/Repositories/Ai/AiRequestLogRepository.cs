using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiRequestLogRepository : Repository<AiRequestLog>, IAiRequestLogRepository
    {
        public AiRequestLogRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
