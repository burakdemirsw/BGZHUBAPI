using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class DistrictRepository : Repository<District>, IDistrictRepository
    {
        public DistrictRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
