using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SocialMediaAccountDescriptionRepository : Repository<SocialMediaAccountDescription>, ISocialMediaAccountDescriptionRepository
    {
        public SocialMediaAccountDescriptionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
