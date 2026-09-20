using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.OperationLog;

namespace Wms.Application.Services
{
    /// <summary>
    /// Tüm WMS modüllerinin ortak işlem günlüğü (dbo.WmsOperationLogs): sipariş aktarımı, fatura,
    /// stok, iade. Yazma işlemi çağıranın transaction'ından bağımsızdır; belge geri alınsa bile
    /// hata izi kalır ve günlük yazılamazsa asıl iş akışı bozulmaz.
    /// </summary>
    public interface IWmsOperationLogService
    {
        Task WriteAsync(WmsOperationLogEntry entry, Guid? userId = null, CancellationToken cancellationToken = default);

        Task WriteRangeAsync(IReadOnlyCollection<WmsOperationLogEntry> entries, Guid? userId = null, CancellationToken cancellationToken = default);

        Task<WmsOperationLogPage> GetPagedAsync(WmsOperationLogQuery query, CancellationToken cancellationToken = default);
    }
}
