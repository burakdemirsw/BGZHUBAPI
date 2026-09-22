using System;
using System.Collections.Generic;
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
    /// Beymen ürünlerini WMS ürün aktarım modeline çevirir. Beymen'de her ürün tek varyanttır (barkod + renk + beden);
    /// aynı model koduna sahip ürünler tek ürün kartında toplanır. Ürün kodu, renk kodu ve beden adı sipariş aktarımıyla
    /// (<c>BeymenOrderSourceAdapter</c>) aynı alanlardan okunur ki iki yoldan gelen varyant aynı kayda düşsün.
    /// </summary>
    public sealed class BeymenItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const string Provider = "beymen";

        // Satıştaki veya stoğu bitmiş ürün aktiftir; onay/revizyon bekleyen ve satışa kapalı ürünler pasif açılır.
        private static readonly string[] ActiveStatuses = ["OnSale", "OutOfStock"];

        private readonly IBeymenService _beymenService;

        public BeymenItemSourceAdapter(IBeymenService beymenService)
        {
            _beymenService = beymenService;
        }

        public string ProviderCode => Provider;

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            // Servis kodu önce model kodu olarak arar; o modelin varyantları zaten tam gelmiştir.
            var products = await _beymenService.GetProductsByProductCodeAsync(companyId, productCode, cancellationToken);
            return Map(await ExpandToModelsAsync(companyId, products, loadedModelCode: productCode.Trim(), cancellationToken));
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var products = await _beymenService.GetProductsByBarcodeAsync(companyId, barcode, cancellationToken);
            return Map(await ExpandToModelsAsync(companyId, products, loadedModelCode: null, cancellationToken));
        }

        /// <summary>
        /// Beymen ürün API'sinde tarih filtresi olmadığından <paramref name="dateField"/> dikkate alınmaz; aralıktaki
        /// siparişlerde geçen modeller aktarılır. Her sayfa, bir sipariş sayfasındaki (100 gönderi) modellerdir.
        /// </summary>
        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            var query = new BeymenProductDateRangeQuery(startDate, endDate, Page: Math.Max(page, 1) - 1, MaxOrderRequests: 1);
            var response = await _beymenService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);
            return new WmsItemSourcePage(Map(response.Products), response.HasMore);
        }

        /// <summary>
        /// Barkod veya stok koduyla tek varyant gelir; kartın eksik renk/bedenleri de açılsın diye modelin tüm varyantları çekilir.
        /// </summary>
        private async Task<List<BeymenCatalogProduct>> ExpandToModelsAsync(
            Guid companyId, List<BeymenCatalogProduct> products, string? loadedModelCode, CancellationToken cancellationToken)
        {
            var result = new List<BeymenCatalogProduct>(products);
            var missingModelCodes = products
                .Select(p => WmsImportText.Trim(p.ModelCode))
                .OfType<string>()
                .Where(code => !string.Equals(code, loadedModelCode, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var modelCode in missingModelCodes)
                result.AddRange(await _beymenService.GetProductsByProductCodeAsync(companyId, modelCode, cancellationToken));

            return result
                .GroupBy(p => WmsImportText.FirstNonEmpty(p.Id, p.Barcode) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }

        private static List<WmsItemImportRequest> Map(IEnumerable<BeymenCatalogProduct> products)
            => products
                .GroupBy(ResolveItemCode, StringComparer.OrdinalIgnoreCase)
                .Select(MapCard)
                .ToList();

        private static WmsItemImportRequest MapCard(IGrouping<string, BeymenCatalogProduct> card)
        {
            var variants = card.Select(product => new WmsImportItemVariant(
                ExternalVariantId: WmsImportText.Trim(product.Id),
                Barcodes: WmsImportText.Trim(product.Barcode) is { } barcode ? [barcode] : [],
                ColorName: WmsImportText.Trim(product.PlatformColor?.Name),
                SizeName: WmsImportText.FirstNonEmpty(product.Size?.Name, product.Size?.Code),
                IsActive: IsActive(product))
            {
                ColorCode = WmsImportText.Trim(product.MerchantColorCode),
                StockCode = WmsImportText.Trim(product.StockCode),
                ImageUrls = product.Images.Select(i => WmsImportText.FirstNonEmpty(i.OriginalPath, i.ThumbnailPath)).OfType<string>().ToList()
            }).ToList();

            var name = card.Select(p => WmsImportText.Trim(p.Name)).FirstOrDefault(n => n is not null) ?? card.Key;

            // Beymen'de ürün kartı kimliği yoktur; kartı model kodu temsil eder.
            return new WmsItemImportRequest(Provider, card.Key, card.Key, name, variants.Any(v => v.IsActive), variants);
        }

        /// <summary>Sipariş aktarımıyla aynı sıra: model kodu → stok kodu → barkod; hiçbiri yoksa "BM-{ürün id}".</summary>
        private static string ResolveItemCode(BeymenCatalogProduct product)
            => WmsImportText.Truncate(WmsImportText.FirstNonEmpty(product.ModelCode, product.StockCode, product.Barcode), 100)
                ?? $"{WmsImportText.ProviderPrefix(Provider)}-{product.Id}";

        private static bool IsActive(BeymenCatalogProduct product)
            => string.IsNullOrWhiteSpace(product.Status)
                || ActiveStatuses.Contains(product.Status.Trim(), StringComparer.OrdinalIgnoreCase);
    }
}
