using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SiteReferenceRepository : Repository<SiteReference>, ISiteReferenceRepository
    {
        public SiteReferenceRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
