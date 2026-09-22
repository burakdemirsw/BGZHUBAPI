using Application.Repositories;
using Wms.Domain.Entities;

namespace Wms.Application.Repositories
{
    /// <summary>Tüm modüllerin ortak işlem günlüğü (dbo.WmsOperationLogs).</summary>
    public interface IWmsOperationLogRepository : IRepository<WmsOperationLog>
    {
    }
}
