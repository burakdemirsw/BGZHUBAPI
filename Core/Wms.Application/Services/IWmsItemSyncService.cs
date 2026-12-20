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

        /// <summary>Sitedeki ürün numarasıyla okunan kartı aktarır (sitenin ürün bildirimi); sitede yoksa boş sonuç döner, hata vermez.</summary>
        Task<WmsItemImportBatchResult> ImportByProductIdAsync(WmsImportItemByProductIdRequest request, Guid? userId, CancellationToken cancellationToken = default);

        Task<WmsItemImportBatchResult> ImportByBarcodeAsync(WmsImportItemByBarcodeRequest request, Guid? userId, CancellationToken cancellationToken = default);

        Task<WmsItemImportBatchResult> ImportByDateRangeAsync(WmsImportItemsByDateRangeRequest request, Guid? userId, CancellationToken cancellationToken = default);

        /// <summary>Mağazanın bütün ürün kartlarını parça parça aktarır; kalan varsa devam edilecek sayfa döner.</summary>
        Task<WmsItemCatalogImportResult> ImportCatalogAsync(WmsImportItemCatalogRequest request, Guid? userId, CancellationToken cancellationToken = default);

        /// <summary>Aralıkta eklenen ya da değişen ürün kartlarını aktarır; sınıra ulaşılırsa <c>HasMore</c> döner (aralık daraltılmalı).</summary>
        Task<WmsItemImportBatchResult> ImportChangedAsync(WmsImportChangedItemsRequest request, Guid? userId, CancellationToken cancellationToken = default);
    }
}
