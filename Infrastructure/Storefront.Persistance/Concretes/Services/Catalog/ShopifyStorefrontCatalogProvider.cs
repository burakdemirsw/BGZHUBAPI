using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;
using Storefront.Domain.Constants;

namespace Storefront.Persistance.Concretes.Services.Catalog;

/// <summary>
/// Shopify ürünlerini Admin API'den (GraphQL) web sitesindeki hâliyle okur. Ürün sitede satışta sayılır: durumu ACTIVE ve
/// Online Store satış kanalında yayında (onlineStoreUrl dolu). Fiyat varyantın satış fiyatıdır, compareAtPrice yüksekse üstü
/// çizili fiyattır; mağaza fiyatları KDV dahil girdiyse (Türkiye'de olağan) KDV dahildir. KDV oranı okunmaz, 0 döner.
/// Ürün ve varyant numarası Shopify kimliğinin sayısal kısmıdır (gid://shopify/ProductVariant/123 → 123); sitenin sepeti
/// (widget.js → SITE_CARTS) varyantı bu numarayla tanır.
/// Ürün barkod ya da SKU ile de bulunur (<see cref="IStorefrontProductLookupProvider"/>; Soru &amp; Cevap'ın Ürün Bilgisi ayarı);
/// Otomasyonlar varyantın ya da stok kaydının numarasıyla da arar (sipariş satırı, stok bildirimi).
/// </summary>
public class ShopifyStorefrontCatalogProvider(IShopifyService shopifyService) : IStorefrontCatalogProvider, IStorefrontProductLookupProvider
{
    private const string ProductGidPrefix = "gid://shopify/Product/";
    private const string VariantGidPrefix = "gid://shopify/ProductVariant/";
    private const string InventoryItemGidPrefix = "gid://shopify/InventoryItem/";
    private const string DefaultCurrency = "TRY";
    private const string DefaultVariantTitle = "Default Title";
    private const string ActiveStatus = "ACTIVE";
    private const string SellWithoutStockPolicy = "CONTINUE";

    /// <summary>
    /// Bir sorguda okunan ürün. Shopify sorgu başına en fazla 1000 puan harcatır; 50 ürünlük sorgu (100 varyant + 20 görselle)
    /// 171 puan tutar (gerçek mağazada ölçüldü, 2026-12-16). Çağıranın istediği sayfa birkaç sorguyla doldurulur.
    /// </summary>
    private const int ChunkSize = 50;

    /// <summary>Stok takibi yapılmayan ürüne yazılan çok büyük adetler toplamda taşmasın diye üst sınır.</summary>
    private const int MaxStock = 1_000_000;

    /// <summary>Resimle arama taramasının indirdiği küçük kopyanın genişliği; Shopify'ın görsel sunucusu boyutu adresten alır.</summary>
    private const int SmallImageWidth = 360;

    /// <summary>İstek sınırına takılınca bekleme süreleri; sonuncusundan sonra hata fırlatılır.</summary>
    private static readonly TimeSpan[] ThrottleDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(16)];

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // Görseller ürünün medyasındandır (video ve 3B model atlanır). 100'den çok varyantı olan ürünün ilk 100 varyantı okunur.
    private const string ProductFields = """
        fragment StorefrontProduct on Product {
          id
          title
          handle
          status
          vendor
          productType
          onlineStoreUrl
          media(first: 20) { nodes { ... on MediaImage { image { url } } } }
          variants(first: 100) {
            nodes { id title sku barcode price compareAtPrice inventoryQuantity inventoryPolicy availableForSale }
          }
        }
        """;

    // Sıra ürün kimliğinedir: tarama sürerken değişen ürün sayfalar arasında yer değiştirmez.
    private const string PageQuery = $$"""
        query StorefrontCatalogPage($first: Int!, $after: String) {
          shop { currencyCode }
          products(first: $first, after: $after, sortKey: ID) {
            nodes { ...StorefrontProduct }
            pageInfo { hasNextPage endCursor }
          }
        }
        {{ProductFields}}
        """;

    private const string ProductQuery = $$"""
        query StorefrontCatalogProduct($id: ID!) {
          shop { currencyCode }
          product(id: $id) { ...StorefrontProduct descriptionHtml }
        }
        {{ProductFields}}
        """;

    // Siparişin satırı varyantı gösterir (Otomasyonlar satırın ürününü bununla okur).
    private const string VariantQuery = $$"""
        query StorefrontCatalogVariant($id: ID!) {
          shop { currencyCode }
          productVariant(id: $id) { product { ...StorefrontProduct descriptionHtml } }
        }
        {{ProductFields}}
        """;

    // Stok bildirimi (inventory_levels/update) yalnız stok kaydını gösterir; varyantı ve ürünü buradan bulunur.
    private const string InventoryItemQuery = $$"""
        query StorefrontCatalogInventoryItem($id: ID!) {
          shop { currencyCode }
          inventoryItem(id: $id) { variant { product { ...StorefrontProduct descriptionHtml } } }
        }
        {{ProductFields}}
        """;

    // Shopify'ın ürün aramasındaki barcode: / sku: süzgeci; benzer kodlu ürünler de dönebilir, birebir tutan seçilir.
    private const string SearchQuery = $$"""
        query StorefrontCatalogSearch($query: String!) {
          shop { currencyCode }
          products(first: 5, query: $query) { nodes { ...StorefrontProduct descriptionHtml } }
        }
        {{ProductFields}}
        """;

    /// <summary>
    /// Shopify sayfa numarası değil imleç (cursor) verir. Tarama sayfaları sırayla ve aynı kapsamda okuduğu için her sayfanın
    /// başladığı imleç burada tutulur: anahtar (şirket, sayfa), değer o sayfanın "after" imleci.
    /// </summary>
    private readonly Dictionary<(Guid CompanyId, int Page), string> pageCursors = [];

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Shopify;

    /// <inheritdoc />
    public async Task<StorefrontCatalogPage> GetPageAsync(Guid companyId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1)
            page = 1;

        string? after = null;
        if (page > 1)
        {
            if (!pageCursors.TryGetValue((companyId, page), out var cursor))
            {
                // Sayfa sırayla istenmediyse (yeni kapsam) imleç baştan yürünerek bulunur.
                var previous = await GetPageAsync(companyId, page - 1, pageSize, cancellationToken);
                if (!previous.HasNext || !pageCursors.TryGetValue((companyId, page), out cursor))
                    return new StorefrontCatalogPage([], false);
            }

            after = cursor;
        }

        var items = new List<StorefrontCatalogProductModel>();
        var hasNext = true;
        while (hasNext && items.Count < Math.Max(pageSize, 1))
        {
            var data = await QueryAsync<PageData>(companyId, PageQuery, new { first = ChunkSize, after }, cancellationToken);
            var products = data.Products ?? throw new InvalidOperationException("Shopify ürün listesi okunamadı.");
            var currency = CurrencyOf(data.Shop);
            items.AddRange((products.Nodes ?? []).Select(p => Map(p, currency)));

            hasNext = products.PageInfo is { HasNextPage: true, EndCursor: not null };
            after = products.PageInfo?.EndCursor;
        }

        if (hasNext && after is not null)
            pageCursors[(companyId, page + 1)] = after;

        return new StorefrontCatalogPage(items, hasNext);
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> GetProductAsync(Guid companyId, string externalProductId, CancellationToken cancellationToken = default)
    {
        // Shopify ürün numarası sayıdır; modelin uydurduğu ya da başka platformdan kalan numara Shopify'a sorulmaz.
        var id = externalProductId.Trim();
        if (!long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            return null;

        var data = await QueryAsync<ProductData>(companyId, ProductQuery, new { id = ProductGidPrefix + id }, cancellationToken);
        return data.Product is { } product
            ? Map(product, CurrencyOf(data.Shop)) with { DescriptionHtml = product.DescriptionHtml }
            : null;
    }

    /// <inheritdoc />
    public async Task<StorefrontCatalogProductModel?> FindProductAsync(Guid companyId, StorefrontProductLookup lookup, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        var value = lookup.Value.Trim();
        if (lookup.Kind == StorefrontProductLookupKind.ProductId)
            return await GetProductAsync(companyId, value, cancellationToken);
        if (lookup.Kind == StorefrontProductLookupKind.VariantId)
            return await GetProductOfAsync<VariantData>(companyId, VariantQuery, VariantGidPrefix, value, d => d.ProductVariant?.Product, d => d.Shop, cancellationToken);
        if (lookup.Kind == StorefrontProductLookupKind.InventoryItemId)
            return await GetProductOfAsync<InventoryItemData>(
                companyId, InventoryItemQuery, InventoryItemGidPrefix, value, d => d.InventoryItem?.Variant?.Product, d => d.Shop, cancellationToken);
        if (value.Length == 0)
            return null;

        var byBarcode = lookup.Kind == StorefrontProductLookupKind.Barcode;
        var search = $"{(byBarcode ? "barcode" : "sku")}:\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
        var data = await QueryAsync<PageData>(companyId, SearchQuery, new { query = search }, cancellationToken);
        var match = (data.Products?.Nodes ?? []).FirstOrDefault(p => (p.Variants?.Nodes ?? [])
            .Any(v => string.Equals((byBarcode ? v.Barcode : v.Sku)?.Trim(), value, StringComparison.OrdinalIgnoreCase)));
        return match is null ? null : Map(match, CurrencyOf(data.Shop)) with { DescriptionHtml = match.DescriptionHtml };
    }

    /// <summary>Varyantın ya da stok kaydının ürünü; numara sayı değilse ya da Shopify bulamazsa null.</summary>
    private async Task<StorefrontCatalogProductModel?> GetProductOfAsync<T>(
        Guid companyId, string query, string gidPrefix, string id,
        Func<T, ProductNode?> productOf, Func<T, ShopData?> shopOf, CancellationToken cancellationToken)
    {
        if (!long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            return null;

        var data = await QueryAsync<T>(companyId, query, new { id = gidPrefix + id }, cancellationToken);
        return productOf(data) is { } product
            ? Map(product, CurrencyOf(shopOf(data))) with { DescriptionHtml = product.DescriptionHtml }
            : null;
    }

    /// <inheritdoc />
    public string GetSmallImageUrl(string imageUrl)
    {
        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) || !IsShopifyImage(uri)
            || uri.Query.Contains("width=", StringComparison.OrdinalIgnoreCase))
            return imageUrl;

        return imageUrl + (string.IsNullOrEmpty(uri.Query) ? "?" : "&") + "width=" + SmallImageWidth.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Shopify'ın görsel sunucusu: cdn.shopify.com ya da mağazanın kendi alan adında /cdn/shop/.</summary>
    private static bool IsShopifyImage(Uri uri)
        => string.Equals(uri.Host, "cdn.shopify.com", StringComparison.OrdinalIgnoreCase)
            || uri.AbsolutePath.StartsWith("/cdn/shop/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sorguyu çalıştırır; istek sınırına takılırsa bekleyip yeniden dener. Okunamayan cevap boş liste değil hatadır: erken
    /// biten tarama ürünleri pasife alırdı.
    /// </summary>
    private async Task<T> QueryAsync<T>(Guid companyId, string query, object variables, CancellationToken cancellationToken)
    {
        var request = new GraphQlQueryRequest(query, JsonSerializer.SerializeToElement(variables));
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var data = await shopifyService.ExecuteGraphQlAsync(companyId, request, cancellationToken)
                    ?? throw new InvalidOperationException("Shopify boş cevap döndü.");
                return data.Deserialize<T>(JsonOptions) ?? throw new InvalidOperationException("Shopify cevabı okunamadı.");
            }
            catch (AppException ex) when (attempt < ThrottleDelays.Length && IsThrottled(ex))
            {
                await Task.Delay(ThrottleDelays[attempt], cancellationToken);
            }
        }
    }

    /// <summary>Shopify istek sınırı: GraphQL "Throttled" hatası ya da HTTP 429.</summary>
    private static bool IsThrottled(AppException ex)
        => ex.Message.Contains("Throttled", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("API hata: 429", StringComparison.Ordinal);

    private static string CurrencyOf(ShopData? shop)
        => shop?.CurrencyCode is { Length: 3 } code ? code.ToUpperInvariant() : DefaultCurrency;

    private static StorefrontCatalogProductModel Map(ProductNode product, string currency)
    {
        var imageUrls = (product.Media?.Nodes ?? [])
            .Select(m => m.Image?.Url)
            .OfType<string>()
            .Where(url => url.Length > 0)
            .Distinct()
            .ToList();

        return new StorefrontCatalogProductModel(
            NumericId(product.Id),
            string.IsNullOrWhiteSpace(product.Title) ? "Ürün" : product.Title.Trim(),
            NullIfEmpty(product.Vendor),
            NullIfEmpty(product.ProductType),
            string.IsNullOrWhiteSpace(product.Handle) ? null : "/products/" + product.Handle.Trim('/'),
            imageUrls,
            string.Equals(product.Status, ActiveStatus, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(product.OnlineStoreUrl),
            (product.Variants?.Nodes ?? []).Select(v => MapVariant(v, currency)).ToList());
    }

    private static StorefrontCatalogVariantModel MapVariant(VariantNode variant, string currency)
    {
        var price = ParseMoney(variant.Price) ?? 0m;
        var compareAt = ParseMoney(variant.CompareAtPrice);
        var quantity = variant.InventoryQuantity ?? 0;
        var barcode = NullIfEmpty(variant.Barcode);

        return new StorefrontCatalogVariantModel(
            NumericId(variant.Id),
            NullIfEmpty(variant.Sku),
            barcode,
            string.IsNullOrWhiteSpace(variant.Title) || variant.Title == DefaultVariantTitle ? "Standart" : variant.Title.Trim(),
            price,
            compareAt > price ? compareAt : null,
            0,
            currency,
            Math.Clamp(quantity, 0, MaxStock),
            true,
            null,
            barcode is null ? [] : [barcode])
        {
            // "Stok bitince de sat" ya da stoğu takip edilmeyen varyant (adedi 0 görünür ama satılır).
            SellsWithoutStock = string.Equals(variant.InventoryPolicy, SellWithoutStockPolicy, StringComparison.OrdinalIgnoreCase)
                || (variant.AvailableForSale && quantity <= 0),
        };
    }

    private static decimal? ParseMoney(string? value)
        => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;

    /// <summary>gid://shopify/ProductVariant/123 → 123.</summary>
    private static string NumericId(string? gid)
        => string.IsNullOrEmpty(gid) ? string.Empty : gid[(gid.LastIndexOf('/') + 1)..];

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record PageData(ShopData? Shop, Connection<ProductNode>? Products);

    private sealed record ProductData(ShopData? Shop, ProductNode? Product);

    private sealed record VariantData(ShopData? Shop, VariantProductNode? ProductVariant);

    private sealed record InventoryItemData(ShopData? Shop, InventoryItemNode? InventoryItem);

    private sealed record VariantProductNode(ProductNode? Product);

    private sealed record InventoryItemNode(VariantProductNode? Variant);

    private sealed record ShopData(string? CurrencyCode);

    private sealed record Connection<T>(List<T>? Nodes, PageInfo? PageInfo);

    private sealed record PageInfo(bool HasNextPage, string? EndCursor);

    private sealed record ProductNode(
        string? Id,
        string? Title,
        string? Handle,
        string? Status,
        string? Vendor,
        string? ProductType,
        string? OnlineStoreUrl,
        string? DescriptionHtml,
        Connection<MediaNode>? Media,
        Connection<VariantNode>? Variants);

    private sealed record MediaNode(ImageNode? Image);

    private sealed record ImageNode(string? Url);

    private sealed record VariantNode(
        string? Id,
        string? Title,
        string? Sku,
        string? Barcode,
        string? Price,
        string? CompareAtPrice,
        int? InventoryQuantity,
        string? InventoryPolicy,
        bool AvailableForSale);
}
