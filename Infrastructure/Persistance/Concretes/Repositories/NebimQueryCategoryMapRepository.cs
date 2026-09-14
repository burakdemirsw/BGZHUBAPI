using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryCategoryMapRepository : Repository<NebimQueryCategoryMap>, INebimQueryCategoryMapRepository
{
    public NebimQueryCategoryMapRepository(AIMessageDbContext context) : base(context)
    {
    }
}