using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionAiDraftRepository : Repository<MarketplaceQuestionAiDraft>, IMarketplaceQuestionAiDraftRepository
    {
        public MarketplaceQuestionAiDraftRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
