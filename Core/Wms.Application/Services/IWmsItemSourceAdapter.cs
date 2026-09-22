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

        /// <summary>Ürün (stok) koduna uyan ürün kartlarını getirir.</summary>
        Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default);

        /// <summary>Barkoda uyan ürün kartını getirir.</summary>
        Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default);

        /// <summary>Tarih aralığındaki ürün kartlarının bir sayfasını getirir; <paramref name="page"/> 1 tabanlıdır.</summary>
        Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default);
    }

    public sealed record WmsItemSourcePage(
        IReadOnlyList<WmsItemImportRequest> Items,
        bool HasMore);
}
