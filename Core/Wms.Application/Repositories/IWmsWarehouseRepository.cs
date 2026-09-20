using Application.Repositories;
using Wms.Domain.Entities;

namespace Wms.Application.Repositories
{
    public interface IWmsWarehouseRepository : IRepository<WmsWarehouse>
    {
    }

    public interface IWmsOfficeRepository : IRepository<WmsOffice>
    {
    }
}
