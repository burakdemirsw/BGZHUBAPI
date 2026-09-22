using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class BackgroundJobRepository : Repository<BackgroundJob>, IBackgroundJobRepository
    {
        public BackgroundJobRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
