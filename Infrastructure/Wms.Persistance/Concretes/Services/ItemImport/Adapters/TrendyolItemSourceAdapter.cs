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
    /// Trendyol onaylı ürünlerini (GET /products/approved) WMS ürün aktarım modeline çevirir.
    /// Trendyol'da content = model + renk kırılımıdır; aynı productMainId'ye bağlı content'ler tek ürün kartında
    /// birleştirilir (ürün kodu = productMainId). Rengin ve bedenin hangi özellikten okunacağı özellik adından,
    /// WMS ayarlarındaki anahtar kelimelerle anlaşılır (ItemImport.ColorVariantKeywords / SizeVariantKeywords).
    /// </summary>
    public sealed class TrendyolItemSourceAdapter : IWmsItemSourceAdapter
    {
        // Trendyol sayfa boyutu en fazla 100; page × size en fazla 10.000.
        private const int PageSize = 100;
        private const int MaxProductCodePages = 10;
        private const string ImageCdnBaseUrl = "https://cdn.dsmcdn.com";

        private readonly ITrendyolService _trendyolService;
        private readonly IWmsSettingService _settingService;

        public TrendyolItemSourceAdapter(ITrendyolService trendyolService, IWmsSettingService settingService)
        {
            _trendyolService = trendyolService;
            _settingService = settingService;
        }

        public string ProviderCode => "trendyol";

        /// <summary>
        /// Ürün kodu Trendyol'da productMainId'dir; eşleşme yoksa aynı değer satıcı stok kodu olarak da denenir.
        /// </summary>
        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var products = await FetchAllPagesAsync(page =>
                _trendyolService.GetApprovedProductsByProductCodeAsync(companyId, productCode, page, PageSize, cancellationToken));

            if (products.Count == 0)
            {
                products = await FetchAllPagesAsync(page =>
                    _trendyolService.GetApprovedProductsAsync(companyId, new TrendyolApprovedProductQuery(StockCode: productCode, Page: page, Size: PageSize), cancellationToken));
            }

            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var response = await _trendyolService.GetApprovedProductsByBarcodeAsync(companyId, barcode, cancellationToken);
            return await MapAsync(companyId, response?.Content ?? [], cancellationToken);
        }

        /// <summary>
        /// Değişen ürünler satıcının varyantı son güncellediği tarihle (VARIANT_MODIFIED_DATE),
        /// yeni ürünler satıcının barkodu açtığı tarihle (VARIANT_CREATED_DATE) süzülür.
        /// </summary>
        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            var dateQueryType = dateField == WmsItemSourceDateField.Created ? "VARIANT_CREATED_DATE" : "VARIANT_MODIFIED_DATE";

            // Sözleşmede sayfa 1 tabanlı, Trendyol'da 0 tabanlıdır.
            var trendyolPage = Math.Max(1, page) - 1;
            var response = await _trendyolService.GetApprovedProductsByDateRangeAsync(companyId, startDate, endDate, dateQueryType, trendyolPage, PageSize, cancellationToken);
            var products = response?.Content ?? [];
            var hasMore = products.Count > 0 && response?.TotalPages is int totalPages && trendyolPage + 1 < totalPages;

            return new WmsItemSourcePage(await MapAsync(companyId, products, cancellationToken), hasMore);
        }

        private static async Task<List<TrendyolApprovedProduct>> FetchAllPagesAsync(Func<int, Task<TrendyolApprovedProductResponse?>> fetchPage)
        {
            var products = new List<TrendyolApprovedProduct>();
            for (var page = 0; page < MaxProductCodePages; page++)
            {
                var response = await fetchPage(page);
                var content = response?.Content ?? [];
                products.AddRange(content);

                if (content.Count == 0 || response?.TotalPages is not int totalPages || page + 1 >= totalPages)
                    break;
            }

            return products;
        }

        private async Task<IReadOnlyList<WmsItemImportRequest>> MapAsync(Guid companyId, List<TrendyolApprovedProduct> products, CancellationToken ct)
        {
            if (products.Count == 0)
                return [];

            var keywords = await WmsItemSourceMapping.LoadVariantKeywordsAsync(_settingService, companyId, ct);

            // Aynı modelin renkleri ayrı content olarak döner; ürün kartı model başına tektir.
            return products
                .GroupBy(ResolveItemCode, StringComparer.OrdinalIgnoreCase)
                .Select(group => Map(group.Key, group.ToList(), keywords.Color, keywords.Size))
                .ToList();
        }

        private WmsItemImportRequest Map(string itemCode, List<TrendyolApprovedProduct> contents, string[] colorKeywords, string[] sizeKeywords)
        {
            var variants = contents
                .SelectMany(content => content.Variants.Select(variant => MapVariant(content, variant, colorKeywords, sizeKeywords)))
                .ToList();

            var first = contents[0];
            var externalProductId = WmsImportText.Trim(first.ProductMainId)
                ?? WmsImportText.InvariantString(first.ContentId);

            return new WmsItemImportRequest(
                SourceProvider: ProviderCode,
                ExternalProductId: externalProductId,
                ItemCode: itemCode,
                Name: WmsImportText.Trim(first.Title) ?? itemCode,
                IsActive: variants.Count == 0 || variants.Any(v => v.IsActive),
                Variants: variants);
        }

        private static WmsImportItemVariant MapVariant(TrendyolApprovedProduct content, TrendyolApprovedProductVariant variant, string[] colorKeywords, string[] sizeKeywords)
        {
            var barcode = WmsImportText.Trim(variant.Barcode);

            // Renk genelde content'te (content = model + renk), beden varyanttadır; önce varyanta bakılır.
            return new WmsImportItemVariant(
                ExternalVariantId: variant.VariantId?.ToString(CultureInfo.InvariantCulture),
                Barcodes: barcode is null ? [] : [barcode],
                ColorName: FindAttributeValue(variant.Attributes, colorKeywords) ?? FindAttributeValue(content.Attributes, colorKeywords),
                SizeName: FindAttributeValue(variant.Attributes, sizeKeywords) ?? FindAttributeValue(content.Attributes, sizeKeywords),
                IsActive: variant.IsArchived != true && variant.IsBlacklisted != true)
            {
                StockCode = WmsImportText.Trim(variant.StockCode),
                ImageUrls = ResolveImageUrls(content)
            };
        }

        /// <summary>Ürün kodu productMainId'dir; boşsa stok kodu, o da yoksa Trendyol content id'si kullanılır.</summary>
        private static string ResolveItemCode(TrendyolApprovedProduct content)
        {
            var code = WmsImportText.FirstNonEmpty(
                content.ProductMainId,
                content.Variants.Select(v => v.StockCode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)),
                WmsImportText.InvariantString(content.ContentId));

            return WmsImportText.Truncate(code, 100) ?? string.Empty;
        }

        /// <summary>
        /// Anahtar kelimeler öncelik sırasıyla denenir: "Renk" ve "Web Color" birlikte gelirse ayardaki ilk kelime ("renk") kazanır.
        /// </summary>
        private static string? FindAttributeValue(List<TrendyolProductAttribute> attributes, string[] keywords)
        {
            foreach (var keyword in keywords)
            {
                var attribute = attributes.FirstOrDefault(a => WmsImportText.NormalizeKey(a.AttributeName).Contains(keyword));
                if (attribute is null)
                    continue;

                var value = WmsImportText.FirstNonEmpty(attribute.AttributeValue, attribute.AttributeValues.Select(v => v.AttributeValue).FirstOrDefault());
                if (value is not null)
                    return value.Trim();
            }

            return null;
        }

        /// <summary>Trendyol görsel yolunu CDN'e göre bağıl ("/mediacenter/...") dönebilir; tam adrese çevrilir.</summary>
        private static List<string> ResolveImageUrls(TrendyolApprovedProduct content) =>
            content.Images
                .Select(i => WmsImportText.Trim(i.Url))
                .OfType<string>()
                .Select(url => url.StartsWith('/') ? ImageCdnBaseUrl + url : url)
                .ToList();
    }
}
