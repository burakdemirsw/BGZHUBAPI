using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class ExtensionRequestLogRepository : Repository<ExtensionRequestLog>, IExtensionRequestLogRepository
    {
        public ExtensionRequestLogRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
