using Wms.Application.Repositories;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Repositories
{
    public class WmsOfficeRepository : WmsRepository<WmsOffice>, IWmsOfficeRepository
    {
        public WmsOfficeRepository(WmsDbContext context) : base(context)
        {
        }
    }
}
