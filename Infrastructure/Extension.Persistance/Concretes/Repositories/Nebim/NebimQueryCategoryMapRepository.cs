using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;
public class NebimQueryCategoryMapRepository : Repository<NebimQueryCategoryMap>, INebimQueryCategoryMapRepository
{
    public NebimQueryCategoryMapRepository(AIMessageDbContext context) : base(context)
    {
    }
}