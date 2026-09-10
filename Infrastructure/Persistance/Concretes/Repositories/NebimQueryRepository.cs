using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryRepository : Repository<NebimQuery>, INebimQueryRepository
{
    public NebimQueryRepository(AIMessageDbContext context) : base(context)
    {
    }
}
