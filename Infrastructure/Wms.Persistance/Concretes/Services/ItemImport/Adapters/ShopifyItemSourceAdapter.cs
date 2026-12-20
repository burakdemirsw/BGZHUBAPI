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
    /// Shopify ürünlerini (Admin GraphQL products) WMS ürün aktarım modeline çevirir. Shopify'da ürün kartı kodu
    /// yoktur; kod varyant SKU'larından türetilir. Seçeneğin renk mi beden mi olduğu seçenek adından, WMS
    /// ayarlarındaki anahtar kelimelerle anlaşılır (ItemImport.ColorVariantKeywords / SizeVariantKeywords).
    /// </summary>
    public sealed class ShopifyItemSourceAdapter : IWmsItemSourceAdapter
    {
        private const string Provider = "shopify";

        // Tek varyantlı üründe Shopify'ın otomatik açtığı seçenek; renk/beden bilgisi taşımaz.
        private const string DefaultOptionName = "Title";

        private readonly IShopifyService _shopifyService;
        private readonly IWmsSettingService _settingService;

        // Shopify cursor ile sayfalar, sözleşme sayfa numarası ister: aynı tarih sorgusunun sonraki sayfa imleçleri
        // scope boyunca burada tutulur (senkron sayfaları sırayla ister).
        private readonly Dictionary<string, string?> _dateCursors = new();

        public ShopifyItemSourceAdapter(IShopifyService shopifyService, IWmsSettingService settingService)
        {
            _shopifyService = shopifyService;
            _settingService = settingService;
        }

        public string ProviderCode => Provider;

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
        {
            var products = await _shopifyService.GetProductsByProductCodeAsync(companyId, productCode, cancellationToken)
                ?? throw new InvalidOperationException("Shopify ürünleri alınamadı.");
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<IReadOnlyList<WmsItemImportRequest>> FetchByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
        {
            var products = await _shopifyService.GetProductsByBarcodeAsync(companyId, barcode, cancellationToken)
                ?? throw new InvalidOperationException("Shopify ürünleri alınamadı.");
            return await MapAsync(companyId, products, cancellationToken);
        }

        public async Task<WmsItemSourcePage> FetchByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, WmsItemSourceDateField dateField, int page, CancellationToken cancellationToken = default)
        {
            var targetPage = Math.Max(1, page);
            var shopifyField = dateField == WmsItemSourceDateField.Created ? ShopifyProductDateField.Created : ShopifyProductDateField.Updated;
            var queryKey = $"{companyId:N}|{startDate:O}|{endDate:O}|{shopifyField}";

            // İmleci bilinmeyen sayfa istenirse (senkron dışı çağrı) baştan ilerlenerek imleç bulunur.
            var currentPage = targetPage;
            while (currentPage > 1 && !_dateCursors.ContainsKey(PageKey(queryKey, currentPage)))
                currentPage--;

            ShopifyProductPage? result = null;
            for (; currentPage <= targetPage; currentPage++)
            {
                var after = currentPage == 1 ? null : _dateCursors[PageKey(queryKey, currentPage)];
                var query = new ShopifyProductDateRangeQuery(startDate, endDate, shopifyField, After: after);
                result = await _shopifyService.GetProductsByDateRangeAsync(companyId, query, cancellationToken)
                    ?? throw new InvalidOperationException("Shopify ürünleri alınamadı.");

                if (result is not { HasNextPage: true, EndCursor: not null })
                    break;

                _dateCursors[PageKey(queryKey, currentPage + 1)] = result.EndCursor;
            }

            // Hedef sayfaya ulaşılamadıysa (ürün listesi daha önce bitti) boş sayfa döner.
            if (result is null || currentPage < targetPage)
                return new WmsItemSourcePage([], false);

            var items = await MapAsync(companyId, result.Items, cancellationToken);
            return new WmsItemSourcePage(items, result is { HasNextPage: true, EndCursor: not null });
        }

        private static string PageKey(string queryKey, int page) => $"{queryKey}|{page}";

        private async Task<IReadOnlyList<WmsItemImportRequest>> MapAsync(Guid companyId, IReadOnlyList<ShopifyProduct> products, CancellationToken ct)
        {
            if (products.Count == 0)
                return [];

            var keywords = await WmsItemSourceMapping.LoadVariantKeywordsAsync(_settingService, companyId, ct);

            return products
                .Where(p => !string.IsNullOrWhiteSpace(p.Id))
                .Select(p => Map(p, keywords.Color, keywords.Size))
                .ToList();
        }

        private static decimal? ParsePrice(string? value) =>
            decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ? price : null;

        private static WmsItemImportRequest Map(ShopifyProduct product, string[] colorKeywords, string[] sizeKeywords)
        {
            var productId = ExtractNumericId(product.Id) ?? product.Id!;
            var imageUrl = WmsImportText.Trim(product.FeaturedMedia?.Preview?.Image?.Url);
            var isActive = string.Equals(product.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase);
            var variantNodes = product.Variants?.Nodes ?? [];

            var variants = variantNodes.Select(v =>
            {
                var (colorName, sizeName) = ResolveOptions(v.SelectedOptions, colorKeywords, sizeKeywords);
                // Shopify'da price ödenen fiyattır; compareAtPrice daha yüksekse indirimsiz (üstü çizili) fiyattır.
                var price = ParsePrice(v.Price);
                var compareAtPrice = ParsePrice(v.CompareAtPrice);
                var (salePrice, listPrice) = WmsItemSourceMapping.ResolvePrices(compareAtPrice > price ? compareAtPrice : price, price);
                return new WmsImportItemVariant(
                    ExternalVariantId: ExtractNumericId(v.Id) ?? v.Id,
                    Barcodes: WmsImportText.Trim(v.Barcode) is { } barcode ? [barcode] : [],
                    ColorName: colorName,
                    SizeName: sizeName,
                    IsActive: isActive)
                {
                    StockCode = WmsImportText.Trim(v.Sku),
                    ImageUrls = imageUrl is not null ? [imageUrl] : [],
                    SalePrice = salePrice,
                    ListPrice = listPrice
                };
            }).ToList();

            return new WmsItemImportRequest(
                SourceProvider: Provider,
                ExternalProductId: productId,
                ItemCode: ResolveItemCode(variantNodes, productId),
                Name: WmsImportText.Trim(product.Title) ?? productId,
                IsActive: isActive,
                Variants: variants);
        }

        /// <summary>
        /// Seçenekleri renk/beden'e ayırır. Adı anahtar kelimelerle eşleşmeyen seçenek (ör. "Materyal") beden boşsa
        /// bedene yazılır: aksi halde yalnızca o seçenekte ayrışan varyantlar WMS'te tek varyanta düşerdi.
        /// </summary>
        private static (string? ColorName, string? SizeName) ResolveOptions(List<ShopifySelectedOption>? options, string[] colorKeywords, string[] sizeKeywords)
        {
            var meaningful = (options ?? [])
                .Where(o => !string.IsNullOrWhiteSpace(o.Value)
                    && !string.Equals(o.Name?.Trim(), DefaultOptionName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var color = meaningful.FirstOrDefault(o => WmsItemSourceMapping.MatchesKeyword(o.Name, colorKeywords));
            var size = meaningful.FirstOrDefault(o => o != color && WmsItemSourceMapping.MatchesKeyword(o.Name, sizeKeywords));
            size ??= meaningful.FirstOrDefault(o => o != color);

            return (WmsImportText.Trim(color?.Value), WmsImportText.Trim(size?.Value));
        }

        /// <summary>
        /// Ürün kodu: tek SKU varsa kendisi; birden fazlaysa ayraçla biten ortak ön ek ("ABC-1-RED-S", "ABC-1-BLU-M" → "ABC-1").
        /// Ön ek ayraçta bitmiyorsa başka ürünün koduyla çakışabileceği için Shopify ürün Id'si kullanılır.
        /// </summary>
        private static string ResolveItemCode(IReadOnlyList<ShopifyProductVariant> variants, string productId) =>
            WmsItemSourceMapping.ResolveModelCode(variants.Select(v => v.Sku), productId);

        /// <summary>"gid://shopify/Product/123" → "123".</summary>
        private static string? ExtractNumericId(string? gid)
        {
            if (string.IsNullOrWhiteSpace(gid))
                return null;

            var tail = gid[(gid.LastIndexOf('/') + 1)..];
            return tail.Length > 0 && tail.All(char.IsDigit) ? tail : null;
        }
    }
}
