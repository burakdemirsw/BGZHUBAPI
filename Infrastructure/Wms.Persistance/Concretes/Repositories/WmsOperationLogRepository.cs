using Wms.Application.Repositories;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Repositories
{
    public class WmsOperationLogRepository : WmsRepository<WmsOperationLog>, IWmsOperationLogRepository
    {
        public WmsOperationLogRepository(WmsDbContext context) : base(context)
        {
        }
    }
}
