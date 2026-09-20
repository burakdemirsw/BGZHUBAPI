using Application.Repositories;
using Wms.Domain.Entities;

namespace Wms.Application.Repositories
{
    /// <summary>Şirket + extension bazlı sipariş aktarım ayarları (dbo.WmsOrderImportSettings).</summary>
    public interface IWmsOrderImportSettingRepository : IRepository<WmsOrderImportSetting>
    {
    }

    /// <summary>Tüm modüllerin ortak işlem günlüğü (dbo.WmsOperationLogs).</summary>
    public interface IWmsOperationLogRepository : IRepository<WmsOperationLog>
    {
    }
}
