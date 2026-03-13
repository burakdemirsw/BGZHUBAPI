using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class SocialMediaAccountRepository : Repository<SocialMediaAccount>, ISocialMediaAccountRepository
    {
        public SocialMediaAccountRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
