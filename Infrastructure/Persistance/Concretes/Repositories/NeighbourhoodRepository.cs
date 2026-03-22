using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NeighbourhoodRepository : Repository<Neighbourhood>, INeighbourhoodRepository
{
    public NeighbourhoodRepository(AIMessageDbContext context) : base(context)
    {
    }
}
