using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ExtensionRequestLogRepository : Repository<ExtensionRequestLog>, IExtensionRequestLogRepository
    {
        public ExtensionRequestLogRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
