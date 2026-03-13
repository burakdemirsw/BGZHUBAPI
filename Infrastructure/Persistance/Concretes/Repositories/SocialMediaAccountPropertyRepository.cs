using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SocialMediaAccountPropertyRepository : Repository<SocialMediaAccountProperty>, ISocialMediaAccountPropertyRepository
    {
        public SocialMediaAccountPropertyRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
