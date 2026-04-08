using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    /// <summary>
    /// FeedSyncJob repository implementasyonu.
    /// </summary>
    public class FeedSyncJobRepository : Repository<FeedSyncJob>, IFeedSyncJobRepository
    {
        public FeedSyncJobRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
