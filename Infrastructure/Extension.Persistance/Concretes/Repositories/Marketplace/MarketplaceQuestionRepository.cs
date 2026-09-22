using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionRepository : Repository<MarketplaceQuestion>, IMarketplaceQuestionRepository
    {
        public MarketplaceQuestionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
