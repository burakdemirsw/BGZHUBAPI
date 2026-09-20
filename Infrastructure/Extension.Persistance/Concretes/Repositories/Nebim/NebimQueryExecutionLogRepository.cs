using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;
public class NebimQueryExecutionLogRepository : Repository<NebimQueryExecutionLog>, INebimQueryExecutionLogRepository
{
    public NebimQueryExecutionLogRepository(AIMessageDbContext context) : base(context)
    {
    }
}
