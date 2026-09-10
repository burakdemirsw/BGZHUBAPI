using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryParameterRepository : Repository<NebimQueryParameter>, INebimQueryParameterRepository
{
    public NebimQueryParameterRepository(AIMessageDbContext context) : base(context)
    {
    }
}
