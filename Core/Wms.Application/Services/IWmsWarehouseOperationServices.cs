using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Operations;

namespace Wms.Application.Services
{
    /// <summary>
    /// Raf işlemleri (okutma ekranı): rafa yerleştirme, rafa ekleme, raftan çıkarma, raftan rafa; raf ve ürün sorgusu; toplu raf
    /// tanımı. Her okutma stok motoruna (<see cref="IWmsStockService"/>) hemen yazılır.
    /// </summary>
    public interface IWmsShelfOperationService
    {
        Task<WmsShelfLookupResponse> GetShelfAsync(WmsShelfLookupRequest request, CancellationToken cancellationToken = default);

        Task<WmsItemLocateResponse> LocateItemAsync(WmsItemLocateRequest request, CancellationToken cancellationToken = default);

        Task<WmsShelfOperationResult> ExecuteAsync(WmsShelfOperationRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<WmsBulkShelfResult> CreateShelvesAsync(WmsBulkShelfRequest request, System.Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Toplama emirleri: toplanacak siparişler, emir açma (raf önerisiyle), atama, iptal; toplayıcının okutması, eksik bildirimi ve
    /// emri bitirme. Toplanan ürün raftan sepete stok motoruyla taşınır.
    /// </summary>
    public interface IWmsPickingOperationService
    {
        Task<WmsPickableOrdersResponse> GetPickableOrdersAsync(WmsPickableOrdersRequest request, CancellationToken cancellationToken = default);

        Task<WmsPickingDetail> CreateAsync(WmsCreatePickingRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<WmsPickingDetail> AssignAsync(WmsAssignPickingRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task CancelAsync(WmsPickingActionRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<WmsPickingSummary>> GetListAsync(WmsPickingListRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<WmsPickingDetail> GetDetailAsync(WmsPickingActionRequest request, CancellationToken cancellationToken = default);

        Task<WmsPickScanResult> ScanAsync(WmsPickScanRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<WmsPickingDetail> MarkMissingAsync(WmsPickMissingRequest request, System.Guid userId, CancellationToken cancellationToken = default);

        Task<WmsPickingDetail> CompleteAsync(WmsPickingActionRequest request, System.Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Paketleme masası: toplanmış emri açar, okutulan ürünü ona ihtiyacı olan siparişe yazar; tamamlanan sipariş paketlendi olur
    /// ve depo stoğundan düşer (sevk).
    /// </summary>
    public interface IWmsPackingService
    {
        Task<WmsPackingSession> OpenAsync(WmsPackingOpenRequest request, CancellationToken cancellationToken = default);

        Task<WmsPackScanResult> ScanAsync(WmsPackScanRequest request, System.Guid userId, CancellationToken cancellationToken = default);
    }
}
