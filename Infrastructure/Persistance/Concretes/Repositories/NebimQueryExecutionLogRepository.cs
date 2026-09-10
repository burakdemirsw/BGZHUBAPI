using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimQueryExecutionLogRepository : Repository<NebimQueryExecutionLog>, INebimQueryExecutionLogRepository
{
    public NebimQueryExecutionLogRepository(AIMessageDbContext context) : base(context)
    {
    }
}
