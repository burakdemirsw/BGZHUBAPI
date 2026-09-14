using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryCategoryRepository : Repository<NebimQueryCategory>, INebimQueryCategoryRepository
{
    public NebimQueryCategoryRepository(AIMessageDbContext context) : base(context)
    {
    }
}