using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionStatusRepository : Repository<MarketplaceQuestionStatus>, IMarketplaceQuestionStatusRepository
    {
        public MarketplaceQuestionStatusRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
