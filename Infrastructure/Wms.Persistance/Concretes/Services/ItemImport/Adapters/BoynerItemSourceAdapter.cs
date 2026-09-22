using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Wms.Application.DTOs.ItemImport;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Services.OrderImport;

namespace Wms.Persistance.Concretes.Services.ItemImport.Adapters
{
    /// <summary>
    /// Boyner ürünlerini WMS ürün aktarım modeline çevirir. Boyner her varyantı (barkod) ayrı satır döner;
    /// aynı model kodunu (productMainId) taşıyan satırlar tek ürün kartının varyantları olarak toplanır.
    /// </summary>
    public sealed class BoynerItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const string Provider = "boyner";

        // Boyner ürün listesi sayfa başına en fazla 200 satır döner.
        private const int PageSize = 200;

        private const string CreatedDateQueryType = "CREATED_DATE";
        private const string LastModifiedDateQueryType = "LAST_MODIFIED_DATE";

        private readonly IBoynerService _boynerService;

        public BoynerItemSourceAdapter(IBoynerService boynerService)
        {
            _boynerService = boynerService;
        }

        public string ProviderCode => Provider;

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var response = await _boynerService.GetProductInfoAsync(companyId, new BoynerProductInfoQuery(ProductCode: productCode), cancellationToken);
            return MapCards(response.Products);
        }

        /// <summary>
        /// Barkod tek varyantı döndürür; kartın diğer renk/bedenleri de açılsın diye model kodunun tüm varyantları çekilir.
        /// </summary>
        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var response = await _boynerService.GetProductInfoAsync(companyId, new BoynerProductInfoQuery(Barcode: barcode), cancellationToken);
            var modelCode = response.Products.Select(p => WmsImportText.Trim(p.ProductMainId)).FirstOrDefault(code => code is not null);
            if (modelCode is null)
                return MapCards(response.Products);

            var siblings = await _boynerService.GetProductInfoAsync(companyId, new BoynerProductInfoQuery(ProductCode: modelCode), cancellationToken);
            return MapCards(siblings.Products.Count > 0 ? siblings.Products : response.Products);
        }

        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            var query = new BoynerProductQuery(
                Page: Math.Max(0, page - 1),
                Size: PageSize,
                StartDate: startDate,
                EndDate: endDate,
                DateQueryType: dateField == WmsItemSourceDateField.Created ? CreatedDateQueryType : LastModifiedDateQueryType);

            var response = await _boynerService.GetProductsAsync(companyId, query, cancellationToken);
            var products = response?.Content ?? [];
            var hasMore = products.Count > 0 && page < (response?.TotalPages ?? 0);

            // Bir modelin varyantları iki sayfaya bölünebilir; sonraki sayfadaki kart aynı koda eksik varyantları ekler.
            return new WmsItemSourcePage(MapCards(products), hasMore);
        }

        internal static List<WmsItemImportRequest> MapCards(IEnumerable<BoynerProduct> products)
            => products
                .Where(p => ResolveItemCode(p) is not null)
                .GroupBy(p => ResolveItemCode(p)!, StringComparer.OrdinalIgnoreCase)
                .Select(MapCard)
                .ToList();

        private static WmsItemImportRequest MapCard(IGrouping<string, BoynerProduct> group)
        {
            var first = group.First();
            var itemCode = WmsImportText.Truncate(group.Key, 100)!;
            var externalId = WmsImportText.FirstNonEmpty(
                first.ProductMainId,
                first.ProductContentId?.ToString(CultureInfo.InvariantCulture),
                first.Id) ?? itemCode;

            var variants = group.Select(product => new WmsImportItemVariant(
                ExternalVariantId: WmsImportText.FirstNonEmpty(product.Id, product.Barcode),
                Barcodes: WmsImportText.Trim(product.Barcode) is { } barcode ? [barcode] : [],
                ColorName: WmsImportText.Trim(product.Color),
                SizeName: WmsImportText.Trim(product.Size),
                IsActive: IsActive(product))
            {
                StockCode = WmsImportText.Trim(product.StockCode),
                ImageUrls = product.Images.Select(i => WmsImportText.Trim(i.Url)).OfType<string>().ToList()
            }).ToList();

            var name = group.Select(p => WmsImportText.Trim(p.Title)).FirstOrDefault(title => title is not null) ?? itemCode;
            return new WmsItemImportRequest(Provider, externalId, itemCode, name, group.Any(IsActive), variants);
        }

        /// <summary>Model kodu yoksa varyantın stok kodu, o da yoksa barkodu ürün kodu sayılır.</summary>
        private static string? ResolveItemCode(BoynerProduct product)
            => WmsImportText.FirstNonEmpty(product.ProductMainId, product.StockCode, product.Barcode);

        private static bool IsActive(BoynerProduct product)
            => product.IsArchived != true && product.IsLocked != true;
    }
}
