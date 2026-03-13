using Application.Repositories;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class ApplicationRepository : Repository<Domain.Entities.Application>, IApplicationRepository
    {
        public ApplicationRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
