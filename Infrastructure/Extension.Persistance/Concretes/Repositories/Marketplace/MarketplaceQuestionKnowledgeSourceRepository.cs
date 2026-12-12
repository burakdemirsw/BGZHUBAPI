using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionKnowledgeSourceRepository : Repository<MarketplaceQuestionKnowledgeSource>, IMarketplaceQuestionKnowledgeSourceRepository
    {
        public MarketplaceQuestionKnowledgeSourceRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
