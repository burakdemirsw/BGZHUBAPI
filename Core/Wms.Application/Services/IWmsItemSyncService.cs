using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.ItemImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Ürün kartlarını sağlayıcıdan (website / pazaryeri) adaptörle çeker ve <see cref="IWmsItemImportService"/>
    /// ile aktarır. Bir kartın hatası diğerlerini durdurmaz; hata sonuçta ve işlem günlüğünde görünür.
    /// </summary>
    public interface IWmsItemSyncService
    {
        Task<WmsItemImportBatchResult> ImportByProductCodeAsync(WmsImportItemByProductCodeRequest request, Guid? userId, CancellationToken cancellationToken = default);

        Task<WmsItemImportBatchResult> ImportByBarcodeAsync(WmsImportItemByBarcodeRequest request, Guid? userId, CancellationToken cancellationToken = default);

        Task<WmsItemImportBatchResult> ImportByDateRangeAsync(WmsImportItemsByDateRangeRequest request, Guid? userId, CancellationToken cancellationToken = default);
    }
}
