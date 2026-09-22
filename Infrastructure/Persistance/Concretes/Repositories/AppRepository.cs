using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AppRepository : Repository<App>, IAppRepository
    {
        public AppRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
