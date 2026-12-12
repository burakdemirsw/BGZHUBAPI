using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;

public class NebimCustomQueryRepository : Repository<NebimCustomQuery>, INebimCustomQueryRepository
{
    public NebimCustomQueryRepository(AIMessageDbContext context) : base(context)
    {
    }
}
