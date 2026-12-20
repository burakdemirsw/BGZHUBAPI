using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.OrderImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Pazaryeri / website servislerinden sipariş çekip <see cref="IWmsOrderImportService"/> ile aktarır.
    /// Kaldığı yeri WmsSyncStates'te (CompanyExtensionId + EntityType) tutar.
    /// </summary>
    public interface IWmsOrderSyncService
    {
        /// <summary>Şirketin aktif pazaryeri/website mağazalarını (veya tek sağlayıcıyı) tarar.</summary>
        Task<List<WmsOrderSyncResult>> SyncCompanyAsync(WmsOrderSyncRequest request, Guid? userId, CancellationToken cancellationToken = default);

        /// <summary>Tüm şirketlerin senkronu açık mağazalarını tarar (arka plan görevi kullanır).</summary>
        Task<List<WmsOrderSyncResult>> SyncAllAsync(CancellationToken cancellationToken = default);

        /// <summary>Tek siparişi sağlayıcıdan numarasıyla çekip aktarır.</summary>
        Task<List<WmsOrderImportResult>> ImportByOrderNumberAsync(WmsImportOrderByNumberRequest request, Guid? userId, CancellationToken cancellationToken = default);

        /// <summary>Şirketin mağaza bazlı senkron durumlarını sayfalayarak getirir.</summary>
        Task<PagedResult<WmsSyncStateResponse>> GetSyncStatesPagedAsync(PaginationRequest request, CancellationToken cancellationToken = default);

        Task SetSyncEnabledAsync(Guid companyId, Guid companyExtensionId, UpdateWmsSyncStateRequest request, Guid? userId);

        /// <summary>
        /// Bildirimi gelen siparişi siteden okuyup aktarır (kaynak: webhook). Şirketin firma veritabanıyla çalışan scope'ta
        /// çağrılır. Webhook ile sipariş alma şirket ayarıyla (<c>OrderSync.WebhookEnabled</c>) açılır, varsayılanı kapalıdır;
        /// kapalıysa, mağazanın sipariş aktarımı kapatıldıysa ya da şirketin işleri durdurulduysa hiçbir şey yapmaz ve boş
        /// döner. Aynı sipariş ikinci kez yazılmaz (aktarım sipariş anahtarıyla eşler).
        /// </summary>
        Task<List<WmsOrderImportResult>> ImportFromWebhookAsync(WmsWebhookOrderRequest request, CancellationToken cancellationToken = default);
    }
}
