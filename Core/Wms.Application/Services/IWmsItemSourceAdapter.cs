using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.ItemImport;

namespace Wms.Application.Services
{
    /// <summary>
    /// Bir sağlayıcının (ticimax ...) ürün kartlarını WMS ürün aktarım modeline çeviren adaptör.
    /// </summary>
    public interface IWmsItemSourceAdapter
    {
        /// <summary>ExtensionDefinitions.Code ile aynı (küçük harf).</summary>
        string ProviderCode { get; }

        /// <summary>
        /// Sağlayıcının tek tarih sorgusunda kabul ettiği en geniş aralık; daha geniş aralık bu boyda parçalanarak
        /// taranır. <c>null</c> = sınır yok.
        /// </summary>
        TimeSpan? MaxDateRange => null;

        /// <summary>
        /// Yeni eklenen kart, hiç düzenlenmese de düzenlenme tarihi sorgusunda gelir mi. Gelmeyebilen sitede değişen ürünler
        /// eklenme tarihiyle de taranır.
        /// </summary>
        bool IsNewItemInModifiedRange => true;

        /// <summary>Ürün (stok) koduna uyan ürün kartlarını getirir.</summary>
        Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

        /// <summary>
        /// Sitedeki ürün numarasına (Ticimax ürün kartı, ikas ürün kimliği) uyan ürün kartını getirir; sitenin ürün bildirimi (webhook)
        /// bu numarayı taşır. Numarayla okunamayan sitede boş döner.
        /// </summary>
        Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductIdAsync(Guid companyId, string productId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WmsItemImportRequest>>([]);

        /// <summary>Barkoda uyan ürün kartını getirir.</summary>
        Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

        /// <summary>Tarih aralığındaki ürün kartlarının bir sayfasını getirir; <paramref name="page"/> 1 tabanlıdır.</summary>
        Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default);

        /// <summary>
        /// Mağazanın <paramref name="until"/> anına (UTC) kadar eklenmiş bütün ürün kartlarının bir sayfasını getirir (ilk aktarım);
        /// <paramref name="page"/> 1 tabanlıdır. Sayfaların arasına günler girebilir: sıra aradaki yeni üründen etkilenmemelidir.
        /// </summary>
        Task<WmsItemSourcePage> FetchCatalogPageAsync(Guid companyId, DateTime until, int page, CancellationToken cancellationToken = default)
            => FetchByDateRangeAsync(companyId, CatalogStart, until, WmsItemSourceDateField.Created, page, cancellationToken);

        /// <summary>Bütün ürünlerin sorulduğu aralığın başı; hiçbir mağazanın ürünü bundan eski değildir.</summary>
        private static readonly DateTime CatalogStart = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    public sealed record WmsItemSourcePage(
        IReadOnlyList<WmsItemImportRequest> Items,
        bool HasMore);
}
