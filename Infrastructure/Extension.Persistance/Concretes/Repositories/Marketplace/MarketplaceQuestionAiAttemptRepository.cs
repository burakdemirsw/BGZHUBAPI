using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionAiAttemptRepository : Repository<MarketplaceQuestionAiAttempt>, IMarketplaceQuestionAiAttemptRepository
    {
        public MarketplaceQuestionAiAttemptRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
