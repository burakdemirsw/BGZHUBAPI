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
    /// Ticimax ürün kartlarını (UrunKarti + Varyasyon) WMS ürün aktarım modeline çevirir.
    /// Renk/beden varyasyon özelliğinin türünden (Renk, Beden) okunur; tür "Diğer" ise özellik adı WMS ayarlarındaki
    /// anahtar kelimelerle eşleştirilir (ItemImport.ColorVariantKeywords / SizeVariantKeywords).
    /// </summary>
    public sealed class TicimaxItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const string Provider = "ticimax";

        // Ticimax ürün select'i sayfa başına en fazla 100 kart döner.
        private const int PageSize = 100;

        private readonly ITicimaxService _ticimaxService;
        private readonly IWmsSettingService _settingService;

        public TicimaxItemSourceAdapter(ITicimaxService ticimaxService, IWmsSettingService settingService)
        {
            _ticimaxService = ticimaxService;
            _settingService = settingService;
        }

        public string ProviderCode => Provider;

        /// <summary>Ticimax düzenlenme tarihini kart düzenlenince yazar; yeni ve hiç düzenlenmemiş kart eklenme tarihiyle bulunur.</summary>
        public bool IsNewItemInModifiedRange => false;

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var products = await _ticimaxService.GetProductsByProductCodeAsync(companyId, productCode, cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        /// <summary>Ticimax'in ürün bildirimindeki ürün kartı numarası (<c>UrunKartiID</c>).</summary>
        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductIdAsync(Guid companyId, string productId, CancellationToken cancellationToken = default)
        {
            if (!int.TryParse(productId, NumberStyles.None, CultureInfo.InvariantCulture, out var cardId) || cardId <= 0)
                return [];
            var products = await _ticimaxService.GetProductsAsync(companyId, new TicimaxProductQuery(ProductCardId: cardId), cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var products = await _ticimaxService.GetProductsByBarcodeAsync(companyId, barcode, cancellationToken);
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            // Ticimax tarihleri Türkiye saatiyle tutar; UTC sorulursa son üç saatin değişikliği gelmez.
            var query = new TicimaxProductDateRangeQuery(
                WmsTime.UtcToTurkey(startDate),
                WmsTime.UtcToTurkey(endDate),
                dateField == WmsItemSourceDateField.Created ? TicimaxProductDateField.Created : TicimaxProductDateField.Modified,
                Page: page,
                PageSize: PageSize);

            var products = await _ticimaxService.GetProductsByDateRangeAsync(companyId, query, cancellationToken);
            return new WmsItemSourcePage(await MapAsync(companyId, products, cancellationToken), products.Count >= PageSize);
        }

        private async Task<List<WmsItemImportRequest>> MapAsync(Guid companyId, List<TicimaxProductResponse> products, CancellationToken ct)
        {
            if (products.Count == 0)
                return [];

            var keywords = await WmsItemSourceMapping.LoadVariantKeywordsAsync(_settingService, companyId, ct);

            return products.Select(p => Map(p, keywords.Color, keywords.Size)).ToList();
        }

        /// <summary>Ticimax fiyatı KDV hariç tutulabilir; WMS'in satış / liste fiyat tipleri KDV dahildir.</summary>
        private static decimal? WithVat(TicimaxVariantResponse variant, double price)
        {
            if (!double.IsFinite(price) || price <= 0 || price > 1_000_000_000)
                return null;

            var value = (decimal)price;
            if (!variant.IsVatIncluded && double.IsFinite(variant.VatRate) && variant.VatRate is > 0 and < 100)
                value *= 1 + (decimal)variant.VatRate / 100;
            return value;
        }

        private static WmsItemImportRequest Map(TicimaxProductResponse product, string[] colorKeywords, string[] sizeKeywords)
        {
            var externalId = product.Id.ToString(CultureInfo.InvariantCulture);
            var itemCode = ResolveItemCode(product);
            var cardImages = product.Images.Select(WmsImportText.Trim).OfType<string>().ToList();

            // Varyantın kendi görseli varsa o esastır; yoksa kartın görselleri kullanılır.
            var variants = product.Variants.Select(v =>
            {
                var (salePrice, listPrice) = WmsItemSourceMapping.ResolvePrices(WithVat(v, v.SalePrice), WithVat(v, v.DiscountedPrice));
                return new WmsImportItemVariant(
                    ExternalVariantId: v.Id.ToString(CultureInfo.InvariantCulture),
                    Barcodes: v.Barcodes,
                    ColorName: FindAttribute(v.Attributes, "Renk", colorKeywords),
                    SizeName: FindAttribute(v.Attributes, "Beden", sizeKeywords),
                    IsActive: v.IsActive)
                {
                    StockCode = WmsImportText.Trim(v.StockCode),
                    ImageUrls = WmsImportText.Trim(v.ImageUrl) is { } variantImage ? [variantImage] : cardImages,
                    SalePrice = salePrice,
                    ListPrice = listPrice,
                    CurrencyCode = WmsImportText.Trim(v.Currency)
                };
            }).ToList();

            return new WmsItemImportRequest(Provider, externalId, itemCode, WmsImportText.Trim(product.Name) ?? itemCode, product.IsActive, variants);
        }

        /// <summary>
        /// Ticimax ürün kartında model kodu yoktur; stok kodu varyasyondadır ("ABC123-SYH-M").
        /// Varyasyonların ortak ön eki model kodu sayılır; ortak ön ek yoksa kart kimliği kullanılır.
        /// </summary>
        private static string ResolveItemCode(TicimaxProductResponse product) =>
            WmsItemSourceMapping.ResolveModelCode(
                product.Variants.Select(v => v.StockCode),
                $"{WmsImportText.ProviderPrefix(Provider)}-{product.Id.ToString(CultureInfo.InvariantCulture)}");

        private static string? FindAttribute(List<TicimaxVariantAttributeResponse> attributes, string type, string[] keywords)
        {
            var byType = attributes.FirstOrDefault(a => string.Equals(a.Type, type, StringComparison.OrdinalIgnoreCase));
            var match = byType ?? attributes.FirstOrDefault(a => WmsItemSourceMapping.MatchesKeyword(a.Name, keywords));

            return WmsImportText.Trim(match?.Value);
        }
    }
}
