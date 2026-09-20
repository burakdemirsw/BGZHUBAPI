using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiToolGapRepository : Repository<AiToolGap>, IAiToolGapRepository
    {
        public AiToolGapRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
