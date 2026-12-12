using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionAiModelMappingRepository : Repository<MarketplaceQuestionAiModelMapping>, IMarketplaceQuestionAiModelMappingRepository
    {
        public MarketplaceQuestionAiModelMappingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
