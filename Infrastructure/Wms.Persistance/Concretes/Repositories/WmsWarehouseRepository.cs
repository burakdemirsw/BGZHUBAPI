using Wms.Application.Repositories;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Repositories
{
    public class WmsWarehouseRepository : WmsRepository<WmsWarehouse>, IWmsWarehouseRepository
    {
        public WmsWarehouseRepository(WmsDbContext context) : base(context)
        {
        }
    }

    public class WmsOfficeRepository : WmsRepository<WmsOffice>, IWmsOfficeRepository
    {
        public WmsOfficeRepository(WmsDbContext context) : base(context)
        {
        }
    }
}
