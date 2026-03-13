using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class CountryRepository : Repository<Country>, ICountryRepository
    {
        public CountryRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
