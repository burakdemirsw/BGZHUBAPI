using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionAiChannelSettingRepository : Repository<MarketplaceQuestionAiChannelSetting>, IMarketplaceQuestionAiChannelSettingRepository
    {
        public MarketplaceQuestionAiChannelSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
