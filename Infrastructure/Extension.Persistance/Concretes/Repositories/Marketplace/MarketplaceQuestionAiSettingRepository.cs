using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionAiSettingRepository : Repository<MarketplaceQuestionAiSetting>, IMarketplaceQuestionAiSettingRepository
    {
        public MarketplaceQuestionAiSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
