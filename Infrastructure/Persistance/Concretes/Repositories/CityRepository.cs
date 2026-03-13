using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CityRepository : Repository<City>, ICityRepository
    {
        public CityRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
