using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionStatusMappingRepository : Repository<MarketplaceQuestionStatusMapping>, IMarketplaceQuestionStatusMappingRepository
    {
        public MarketplaceQuestionStatusMappingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
