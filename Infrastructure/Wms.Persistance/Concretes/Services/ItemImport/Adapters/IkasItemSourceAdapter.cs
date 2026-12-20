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
    /// İkas ürünlerini (listProduct) WMS ürün aktarım modeline çevirir. İkas'ta ürün kartı kodu yoktur; kod
    /// varyant SKU'larından türetilir. Varyant değerlerinin renk mi beden mi olduğu varyant tipinin adından,
    /// WMS ayarlarındaki anahtar kelimelerle anlaşılır (ItemImport.ColorVariantKeywords / SizeVariantKeywords).
    /// </summary>
    public sealed class IkasItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const int PageSize = 100;

        private readonly IIkasService _ikasService;
        private readonly IWmsSettingService _settingService;
        private readonly Dictionary<(Guid CompanyId, DateTime StartDate, DateTime EndDate), int> _createdScanNextPage = new();

        public IkasItemSourceAdapter(IIkasService ikasService, IWmsSettingService settingService)
        {
            _ikasService = ikasService;
            _settingService = settingService;
        }

        public string ProviderCode => "ikas";

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var products = await _ikasService.GetProductsBySkusAsync(companyId, [productCode], cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        /// <summary>ikas'ın ürün bildirimindeki ürün kimliği.</summary>
        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductIdAsync(Guid companyId, string productId, CancellationToken cancellationToken = default)
        {
            var products = await _ikasService.GetProductsAsync(companyId, new IkasProductQuery(ProductId: productId.Trim(), Limit: 1), cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var products = await _ikasService.GetProductsByBarcodesAsync(companyId, [barcode], cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            if (dateField != WmsItemSourceDateField.Created)
            {
                var result = await _ikasService.GetProductsByDateRangeAsync(companyId,
                    new IkasProductsByDateQuery(StartDate: startDate, EndDate: endDate, Page: Math.Max(1, page), Limit: PageSize), cancellationToken);
                return new WmsItemSourcePage(await MapAsync(companyId, result.Products, cancellationToken), result.HasNext);
            }

            // İkas yalnızca updatedAt ile filtreler. Aralıkta eklenen ürün en az eklenme anında güncellendiği için
            // alt sınırla çekilir, eklenme tarihi burada süzülür. Süzme sonucu boş sayfa çağıranın döngüsünü
            // bitireceği için eşleşme bulunana kadar İkas'ın sonraki sayfalarına geçilir; kaldığı sayfa bu
            // (istek ömürlü) adaptörde tutulur.
            var scanKey = (companyId, startDate, endDate);
            var sourcePage = page <= 1 ? 1 : _createdScanNextPage.GetValueOrDefault(scanKey, page);

            while (true)
            {
                var result = await _ikasService.GetProductsByDateRangeAsync(companyId,
                    new IkasProductsByDateQuery(StartDate: startDate, Page: sourcePage, Limit: PageSize), cancellationToken);
                sourcePage++;
                _createdScanNextPage[scanKey] = sourcePage;

                var created = result.Products.Where(p => p.CreatedAt >= startDate && p.CreatedAt <= endDate).ToList();
                if (created.Count > 0 || !result.HasNext)
                    return new WmsItemSourcePage(await MapAsync(companyId, created, cancellationToken), result.HasNext);
            }
        }

        /// <summary>
        /// Bütün katalog tarih süzgeci olmadan listelenir: İkas tarihle süzmediği için tarihli sorgu her sayfada kataloğu baştan
        /// tarar. Liste en son güncellenenden başlar; tarama sürerken güncellenen kart başa geçer, değişen ürün taraması onu alır.
        /// </summary>
        public async Task<WmsItemSourcePage> FetchCatalogPageAsync(Guid companyId, DateTime until, int page, CancellationToken cancellationToken = default)
        {
            var products = await _ikasService.GetProductsAsync(companyId, new IkasProductQuery(Page: Math.Max(1, page), Limit: PageSize), cancellationToken);
            return new WmsItemSourcePage(await MapAsync(companyId, products, cancellationToken), products.Count > 0);
        }

        private async Task<IReadOnlyList<WmsItemImportRequest>> MapAsync(Guid companyId, List<IkasProductDetailResponse> products, CancellationToken ct)
        {
            if (products.Count == 0)
                return [];

            var keywords = await WmsItemSourceMapping.LoadVariantKeywordsAsync(_settingService, companyId, ct);

            return products.Select(p => Map(p, keywords.Color, keywords.Size)).ToList();
        }

        private WmsItemImportRequest Map(IkasProductDetailResponse product, string[] colorKeywords, string[] sizeKeywords)
        {
            var variants = product.Variants.Select(v =>
            {
                var (salePrice, listPrice) = WmsItemSourceMapping.ResolvePrices(v.SellPrice, v.DiscountPrice);
                return new WmsImportItemVariant(
                    ExternalVariantId: v.Id,
                    Barcodes: v.Barcodes.Where(b => !string.IsNullOrWhiteSpace(b)).Select(b => b.Trim()).ToList(),
                    ColorName: FindVariantValue(v.VariantValues, colorKeywords),
                    SizeName: FindVariantValue(v.VariantValues, sizeKeywords),
                    IsActive: v.IsActive)
                {
                    StockCode = WmsImportText.Trim(v.Sku),
                    SalePrice = salePrice,
                    ListPrice = listPrice,
                    CurrencyCode = WmsImportText.Trim(v.Currency)
                };
            }).ToList();

            return new WmsItemImportRequest(
                SourceProvider: ProviderCode,
                ExternalProductId: product.Id,
                ItemCode: ResolveItemCode(product),
                Name: WmsImportText.Trim(product.Name) ?? product.Id,
                IsActive: variants.Count == 0 || variants.Any(v => v.IsActive),
                Variants: variants);
        }

        /// <summary>
        /// Ürün kodu: tek SKU varsa kendisi; birden fazlaysa ayraçla biten ortak ön ek ("ABC-1-RED-S", "ABC-1-BLU-M" → "ABC-1").
        /// Ön ek ayraçta bitmiyorsa ("1001", "1002" → "100") başka ürünün koduyla çakışabileceği için İkas ürün Id'si kullanılır.
        /// </summary>
        private static string ResolveItemCode(IkasProductDetailResponse product) =>
            WmsItemSourceMapping.ResolveModelCode(product.Variants.Select(v => v.Sku), product.Id);

        private static string? FindVariantValue(List<IkasVariantValueResponse> values, string[] keywords)
            => values.FirstOrDefault(v => WmsItemSourceMapping.MatchesKeyword(v.Name, keywords))?.Value;
    }
}
