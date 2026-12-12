using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionKnowledgeTypeRepository : Repository<MarketplaceQuestionKnowledgeType>, IMarketplaceQuestionKnowledgeTypeRepository
    {
        public MarketplaceQuestionKnowledgeTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
