using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiToolGapReasonRepository : Repository<AiToolGapReason>, IAiToolGapReasonRepository
    {
        public AiToolGapReasonRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
