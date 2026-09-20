using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;
public class NebimQueryRepository : Repository<NebimQuery>, INebimQueryRepository
{
    public NebimQueryRepository(AIMessageDbContext context) : base(context)
    {
    }
}
