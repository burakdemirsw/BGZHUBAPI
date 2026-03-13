using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ApplicationPropertyRepository : Repository<ApplicationProperty>, IApplicationPropertyRepository
    {
        public ApplicationPropertyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
