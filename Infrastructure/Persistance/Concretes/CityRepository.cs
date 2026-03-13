using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class CityRepository : Repository<City>, ICityRepository
    {
        public CityRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
