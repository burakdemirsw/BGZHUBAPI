using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AiToolGapRepository : Repository<AiToolGap>, IAiToolGapRepository
    {
        public AiToolGapRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
