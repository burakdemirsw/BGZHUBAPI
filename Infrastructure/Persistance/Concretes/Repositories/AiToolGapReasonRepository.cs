using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiToolGapReasonRepository : Repository<AiToolGapReason>, IAiToolGapReasonRepository
    {
        public AiToolGapReasonRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
