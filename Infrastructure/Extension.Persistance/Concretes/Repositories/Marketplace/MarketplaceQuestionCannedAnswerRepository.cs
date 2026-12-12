using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class MarketplaceQuestionCannedAnswerRepository : Repository<MarketplaceQuestionCannedAnswer>, IMarketplaceQuestionCannedAnswerRepository
    {
        public MarketplaceQuestionCannedAnswerRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
