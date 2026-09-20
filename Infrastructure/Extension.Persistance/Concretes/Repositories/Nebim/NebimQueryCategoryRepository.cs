using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;
public class NebimQueryCategoryRepository : Repository<NebimQueryCategory>, INebimQueryCategoryRepository
{
    public NebimQueryCategoryRepository(AIMessageDbContext context) : base(context)
    {
    }
}