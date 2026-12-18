using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Extension.Persistance.Concretes.Services.Website.RateLimit;

namespace Extension.Persistance.Concretes.Services.Website;
public partial class IkasService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    IkasRequestLimiter requestLimiter,
    IMemoryCache memoryCache,
    ILogger<IkasService> logger) : IIkasService
{
    private const string ProviderCode = "ikas";
    private const string DefaultApiVersion = "v1";
    private static readonly TimeSpan AccessTokenRefreshSkew = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    // Eşik (MaxStockCount) taramasında API'ye yük bindirmemek için en fazla 10 × 200 kayıt okunur.
    private const int MaxStockScanPages = 10;

    // Tek istekte aranabilecek kod sayısı; her kod hem barkod hem SKU olarak sorgulanır.
    private const int MaxStockCodeCount = 50;

    // listProduct sayfa başına en fazla 200 ürün döndürür.
    private const int MaxProductPageLimit = 200;

    // Bir kod çok sayıda ürüne bağlı olabildiği için kod aramasında en fazla 10 × 200 ürün okunur.
    private const int MaxProductScanPages = 10;

    // Tarih aralığı sorgusunda en fazla 50 × 200 ürün taranır (listProduct tarih filtresi almaz).
    private const int MaxDateScanPages = 50;

    // Her sayfa kataloğu baştan taradığı için bütün kayıtları isteyen çağıran (Excel) hepsini tek sayfada alabilir.
    private const int MaxDateRangePageLimit = MaxDateScanPages * MaxProductPageLimit;

    // Kod/barkod bazlı ürün sorgusunda tek istekte kabul edilen kod sayısı (50'lik parçalar halinde sorgulanır).
    private const int MaxProductLookupCodeCount = 200;

    // listCustomer sayfa başına en fazla 200 kayıt döndürür.
    private const int MaxCustomerPageLimit = 200;

    private readonly SemaphoreSlim _accessTokenLock = new(1, 1);
    private string _cachedAccessToken = string.Empty;
    /// <summary>Belirtecin mağazası ve uygulaması: aynı kapsamda başka bir şirket için çağrılırsa yeni belirteç alınır.</summary>
    private (string StoreName, string ApiKey) _cachedAccessTokenOwner;
    private DateTime _cachedAccessTokenExpiresAtUtc = DateTime.MinValue;

    /// <summary>
    /// İkas üzerinde order number ile tekil siparişi getirir.
    /// </summary>
    public async Task<List<IkasOrder>> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);

        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, "ikas_get_order");
            isLocalContext = true;
        }

        try
        {
            var query = SanitizeQuery(new IkasOrderQuery(OrderNumber: orderNumber.Trim(), Page: 1, Limit: 1));
            var graphQlQuery = IkasGraphQlQueries.BuildListOrderQuery(query);

            var responseData = await RunGraphQlQueryAsync<IkasOrderResponse>(companyId, graphQlQuery, cancellationToken: cancellationToken);
            var orders = responseData?.Data?.ListOrder?.Data;

            return orders is { Count: > 0 } ? [orders[0]] : [];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "İkas tekil sipariş getirme başarısız. CompanyId={CompanyId}, OrderNumber={OrderNumber}", companyId, orderNumber);
            throw;
        }
        finally
        {
            if (isLocalContext)
            {
                contextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// Siparişleri filtre ve sayfalama ile listeler; tarih filtresi orderedAt alanına uygulanır.
    /// </summary>
    public Task<IkasOrderPage> GetOrdersAsync(Guid companyId, IkasOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.IkasInvalidDateRange;

        if (IkasInvoiceStatuses.Normalize(query.InvoiceStatus) is { } invoiceStatus)
            return ExecuteWithLogContextAsync(companyId, "ikas_get_orders",
                () => GetOrdersByInvoiceStatusAsync(companyId, SanitizeQuery(query) with { InvoiceStatus = invoiceStatus }, cancellationToken));

        return ExecuteWithLogContextAsync(companyId, "ikas_get_orders", async () =>
        {
            var sanitizedQuery = SanitizeQuery(query);
            var graphQlQuery = IkasGraphQlQueries.BuildListOrderQuery(sanitizedQuery);

            var response = await RunGraphQlQueryAsync<IkasOrderResponse>(companyId, graphQlQuery, cancellationToken: cancellationToken);
            var page = response?.Data?.ListOrder;

            return new IkasOrderPage(
                page?.Data ?? [],
                page?.HasNext ?? false,
                page?.Page ?? sanitizedQuery.Page,
                page?.Limit ?? sanitizedQuery.Limit,
                page?.Count ?? 0);
        });
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün & Stok
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürünleri listProduct ile arar; varyant değer adları ve depo adları çözülerek döner.
    /// </summary>
    public Task<List<IkasProductDetailResponse>> GetProductsAsync(Guid companyId, IkasProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ExecuteWithLogContextAsync(companyId, "ikas_get_products", async () =>
        {
            var filter = new IkasProductFilter(
                Ids: ToSingleItemList(query.ProductId),
                Skus: ToSingleItemList(query.Sku),
                Barcodes: ToSingleItemList(query.Barcode),
                Search: string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim());

            var limit = Math.Clamp(query.Limit <= 0 ? 20 : query.Limit, 1, MaxProductPageLimit);
            var page = await ListProductsAsync(companyId, filter, NormalizePage(query.Page), limit, cancellationToken);
            var variantTypes = await GetVariantTypesAsync(companyId, page.Products, cancellationToken);

            return page.Products.Select(p => MapToProductResponse(p, variantTypes, page.LocationNames)).ToList();
        });
    }

    /// <summary>
    /// Ürün kodu (varyant SKU) listesine uyan ürünleri getirir; ürünün eşleşmeyen varyantları da döner.
    /// </summary>
    public Task<List<IkasProductDetailResponse>> GetProductsBySkusAsync(Guid companyId, IReadOnlyCollection<string> skus, CancellationToken cancellationToken = default)
    {
        var codes = NormalizeCodes(skus);
        return ExecuteWithLogContextAsync(companyId, "ikas_get_products_by_sku",
            () => ListProductsByCodesAsync(companyId, codes, chunk => new IkasProductFilter(Skus: chunk), cancellationToken));
    }

    /// <summary>
    /// Barkod listesine uyan ürünleri getirir; ürünün eşleşmeyen varyantları da döner.
    /// </summary>
    public Task<List<IkasProductDetailResponse>> GetProductsByBarcodesAsync(Guid companyId, IReadOnlyCollection<string> barcodes, CancellationToken cancellationToken = default)
    {
        var codes = NormalizeCodes(barcodes);
        return ExecuteWithLogContextAsync(companyId, "ikas_get_products_by_barcode",
            () => ListProductsByCodesAsync(companyId, codes, chunk => new IkasProductFilter(Barcodes: chunk), cancellationToken));
    }

    /// <summary>
    /// Son güncellenme tarihi (updatedAt) aralığındaki ürünleri sayfalı getirir; en son güncellenen önce gelir.
    /// </summary>
    public Task<IkasProductPage> GetProductsByDateRangeAsync(Guid companyId, IkasProductsByDateQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!query.StartDate.HasValue && !query.EndDate.HasValue)
            throw AppErrors.IkasProductDateRangeRequired;
        if (query.StartDate > query.EndDate)
            throw AppErrors.IkasInvalidDateRange;

        return ExecuteWithLogContextAsync(companyId, "ikas_get_products_by_date", async () =>
        {
            var page = NormalizePage(query.Page);
            var limit = Math.Clamp(query.Limit <= 0 ? 50 : query.Limit, 1, MaxDateRangePageLimit);

            var result = await ListProductsByUpdatedAtAsync(companyId, query.StartDate, query.EndDate, (page - 1) * limit, limit, cancellationToken);
            var variantTypes = await GetVariantTypesAsync(companyId, result.Products, cancellationToken);

            return new IkasProductPage(
                result.Products.Select(p => MapToProductResponse(p, variantTypes, result.LocationNames)).ToList(),
                result.HasNext,
                page,
                limit);
        });
    }

    /// <summary>
    /// updatedAt aralığındaki ürünlerden <paramref name="skip"/> sonrasını <paramref name="take"/> kadar döndürür.
    /// listProduct tarih filtresi almadığı için "-updatedAt" sıralı sayfalar baştan taranır: aralıktan yeni ürünler
    /// atlanır, alt sınırın altına inilince durulur. Sıralamanın tutmadığı görülürse erken durma kapatılır ve tüm
    /// katalog taranır. Tarama sınırına aralık bitmeden ulaşılırsa eksik sonuç yerine hata verilir.
    /// </summary>
    private async Task<IkasProductListPage> ListProductsByUpdatedAtAsync(
        Guid companyId, DateTime? startDate, DateTime? endDate, int skip, int take, CancellationToken cancellationToken)
    {
        var from = startDate.HasValue ? new DateTimeOffset(startDate.Value).ToUnixTimeMilliseconds() : long.MinValue;
        var to = endDate.HasValue ? new DateTimeOffset(endDate.Value).ToUnixTimeMilliseconds() : long.MaxValue;

        var matches = new List<IkasListProduct>();
        var locationNames = new Dictionary<string, string>();
        var isSorted = true;
        long? previous = null;

        for (var sourcePage = 1; sourcePage <= MaxDateScanPages; sourcePage++)
        {
            var result = await ListProductsAsync(companyId, new IkasProductFilter(), sourcePage, MaxProductPageLimit, cancellationToken);
            locationNames = result.LocationNames;

            foreach (var product in result.Products)
            {
                var updatedAt = product.UpdatedAt ?? long.MinValue;
                if (previous < updatedAt)
                    isSorted = false;
                previous = updatedAt;

                if (updatedAt >= from && updatedAt <= to)
                    matches.Add(product);
            }

            // Bir fazlası HasNext'i belirler.
            var isPageFilled = matches.Count > skip + take;
            var isBelowRange = isSorted && previous < from;
            if (!result.HasNext || isPageFilled || isBelowRange)
                return new IkasProductListPage(matches.Skip(skip).Take(take).ToList(), isPageFilled, locationNames);
        }

        throw AppErrors.IkasProductDateScanLimitExceeded(MaxDateScanPages * MaxProductPageLimit);
    }

    private async Task<List<IkasProductDetailResponse>> ListProductsByCodesAsync(
        Guid companyId, List<string> codes, Func<string[], IkasProductFilter> filterFactory, CancellationToken cancellationToken)
    {
        var products = new List<IkasListProduct>();
        var locationNames = new Dictionary<string, string>();

        // "in" filtresi çok uzun listede isteği büyüttüğü için kodlar parça parça sorgulanır.
        foreach (var chunk in codes.Chunk(MaxStockCodeCount))
        {
            var result = await ListAllProductsAsync(companyId, filterFactory(chunk), cancellationToken);
            products.AddRange(result.Products);
            locationNames = result.LocationNames;
        }

        var distinctProducts = products.DistinctBy(p => p.Id).ToList();
        var variantTypes = await GetVariantTypesAsync(companyId, distinctProducts, cancellationToken);

        return distinctProducts.Select(p => MapToProductResponse(p, variantTypes, locationNames)).ToList();
    }

    private static List<string> NormalizeCodes(IReadOnlyCollection<string>? codes)
    {
        var normalized = (codes ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (normalized.Count == 0)
            throw AppErrors.IkasProductCodesRequired;
        if (normalized.Count > MaxProductLookupCodeCount)
            throw AppErrors.IkasTooManyProductCodes(MaxProductLookupCodeCount);

        return normalized;
    }

    /// <summary>
    /// Barkod veya ürün kodu (SKU) ile varyant stoklarını getirir. Kullanıcı kodun hangi alana ait olduğunu
    /// genelde bilmediği için her kod hem barkod hem SKU olarak aranır.
    /// Kod verilmeyip MaxStockCount verilirse kritik stok taraması yapılır.
    /// </summary>
    public Task<List<IkasVariantStockResponse>> GetStocksAsync(Guid companyId, IkasStockQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var codes = (query.Codes ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxStockCodeCount)
            .ToList();

        if (codes.Count == 0 && !query.MaxStockCount.HasValue)
            throw AppErrors.IkasStockFilterRequired;

        return ExecuteWithLogContextAsync(companyId, "ikas_get_stocks", async () =>
        {
            var limit = Math.Clamp(query.Limit <= 0 ? 50 : query.Limit, 1, 200);
            var variantStocks = codes.Count > 0
                ? await GetVariantStocksByCodesAsync(companyId, codes, cancellationToken)
                : await GetLowStockCandidatesAsync(companyId, query, limit, cancellationToken);

            return variantStocks
                .Select(v => FilterByStockLocation(v, query.StockLocationId))
                .Where(v => !query.MaxStockCount.HasValue || v.TotalStock <= query.MaxStockCount.Value)
                .Take(limit)
                .ToList();
        });
    }

    /// <summary>
    /// Mağazanın stok lokasyonlarını getirir.
    /// </summary>
    public Task<List<IkasStockLocationResponse>> GetStockLocationsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_get_stock_locations", async () =>
        {
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasStockLocationData>>(
                companyId, IkasGraphQlQueries.ListStockLocationsQuery, cancellationToken: cancellationToken);

            return response?.Data?.ListStockLocation?
                .Where(l => l.Deleted != true)
                .Select(l => new IkasStockLocationResponse(l.Id, l.Name, l.Type))
                .ToList() ?? [];
        });

    /// <summary>
    /// Stok sayılarını mutlak değer olarak yazar.
    /// </summary>
    public Task<bool> UpdateStocksAsync(Guid companyId, UpdateIkasStockRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Items is not { Count: > 0 })
            throw AppErrors.IkasUpdateItemsRequired;
        if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.ProductId) || string.IsNullOrWhiteSpace(i.VariantId)))
            throw AppErrors.IkasProductVariantIdRequired;
        if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.StockLocationId)))
            throw AppErrors.IkasStockLocationIdRequired;
        if (request.Items.Any(i => i.StockCount < 0))
            throw AppErrors.IkasNegativeValueNotAllowed;

        return ExecuteWithLogContextAsync(companyId, "ikas_update_stocks", async () =>
        {
            var input = new
            {
                productStockLocationInputs = request.Items.Select(i => new
                {
                    productId = i.ProductId.Trim(),
                    variantId = i.VariantId.Trim(),
                    stockLocationId = i.StockLocationId.Trim(),
                    stockCount = i.StockCount
                })
            };

            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasSaveStocksData>>(
                companyId, IkasGraphQlQueries.SaveStocksMutation, new { input }, cancellationToken);

            return response?.Data?.SaveProductStockLocations == true;
        });
    }

    /// <summary>
    /// Varyant fiyatlarını günceller.
    /// </summary>
    public Task<bool> UpdateVariantPricesAsync(Guid companyId, UpdateIkasVariantPricesRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Items is not { Count: > 0 })
            throw AppErrors.IkasUpdateItemsRequired;
        if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.ProductId) || string.IsNullOrWhiteSpace(i.VariantId)))
            throw AppErrors.IkasProductVariantIdRequired;
        if (request.Items.Any(i => i.SellPrice < 0 || i.DiscountPrice < 0 || i.BuyPrice < 0))
            throw AppErrors.IkasNegativeValueNotAllowed;

        return ExecuteWithLogContextAsync(companyId, "ikas_update_variant_prices", async () =>
        {
            var priceListId = string.IsNullOrWhiteSpace(request.PriceListId) ? null : request.PriceListId.Trim();
            var input = new
            {
                priceListId,
                variantPriceInputs = request.Items.Select(i => new
                {
                    productId = i.ProductId.Trim(),
                    variantId = i.VariantId.Trim(),
                    price = new
                    {
                        sellPrice = i.SellPrice,
                        discountPrice = i.DiscountPrice,
                        buyPrice = i.BuyPrice,
                        currency = string.IsNullOrWhiteSpace(i.Currency) ? null : i.Currency.Trim(),
                        priceListId
                    }
                })
            };

            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasSaveVariantPricesData>>(
                companyId, IkasGraphQlQueries.SaveVariantPricesMutation, new { input }, cancellationToken);

            return response?.Data?.SaveVariantPrices == true;
        });
    }

    private async Task<List<IkasVariantStockResponse>> GetVariantStocksByCodesAsync(Guid companyId, List<string> codes, CancellationToken cancellationToken)
    {
        // listProduct'ta sku ve barcodeList filtreleri birlikte verilirse ikisi birden eşleşmek zorunda kalır; ayrı sorgulanır.
        var byBarcode = await ListAllProductsAsync(companyId, new IkasProductFilter(Barcodes: codes), cancellationToken);
        var bySku = await ListAllProductsAsync(companyId, new IkasProductFilter(Skus: codes), cancellationToken);

        var products = byBarcode.Products.Concat(bySku.Products).DistinctBy(p => p.Id).ToList();
        var locationNames = byBarcode.LocationNames.Count > 0 ? byBarcode.LocationNames : bySku.LocationNames;
        var variantTypes = await GetVariantTypesAsync(companyId, products, cancellationToken);
        var codeSet = codes.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Arama ürünün tüm varyantlarını döndürür; yalnızca kodu eşleşen varyantlar tutulur.
        return products
            .SelectMany(p => MapToVariantStocks(p, variantTypes, locationNames))
            .Where(v => (v.Sku is not null && codeSet.Contains(v.Sku)) || v.Barcodes.Any(codeSet.Contains))
            .ToList();
    }

    /// <summary>
    /// API stok adedine göre filtre sunmadığı için depo kayıtları sayfa sayfa taranır; eşiğin altındaki
    /// kayıtların varyantları ürün aramasıyla zenginleştirilir. Hiç stok kaydı olmayan varyantlar bu taramada görünmez.
    /// </summary>
    private async Task<List<IkasVariantStockResponse>> GetLowStockCandidatesAsync(Guid companyId, IkasStockQuery query, int limit, CancellationToken cancellationToken)
    {
        var candidateVariantIds = new List<string>();
        var candidateProductIds = new HashSet<string>();

        for (var page = 1; page <= MaxStockScanPages && candidateVariantIds.Count < limit; page++)
        {
            var variables = new
            {
                stockLocationId = string.IsNullOrWhiteSpace(query.StockLocationId) ? null : new { eq = query.StockLocationId.Trim() },
                pagination = new { page, limit = 200 }
            };

            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasStockListData>>(
                companyId, IkasGraphQlQueries.ListStocksQuery, variables, cancellationToken);

            var pageData = response?.Data?.ListProductStockLocation;
            foreach (var stock in pageData?.Data ?? [])
            {
                if (stock.Deleted == true || stock.StockCount > query.MaxStockCount!.Value || candidateVariantIds.Contains(stock.VariantId))
                    continue;

                candidateVariantIds.Add(stock.VariantId);
                candidateProductIds.Add(stock.ProductId);
            }

            if (pageData?.HasNext != true)
                break;
        }

        var variantIdSet = candidateVariantIds.ToHashSet();
        var products = new List<IkasListProduct>();
        var locationNames = new Dictionary<string, string>();

        // Her parça en fazla bir sayfa limiti kadar ID içerdiği için tek sayfa yeterlidir.
        foreach (var productIdChunk in candidateProductIds.Chunk(MaxProductPageLimit))
        {
            var page = await ListProductsAsync(companyId, new IkasProductFilter(Ids: productIdChunk), 1, MaxProductPageLimit, cancellationToken);
            products.AddRange(page.Products);
            locationNames = page.LocationNames;
        }

        var variantTypes = await GetVariantTypesAsync(companyId, products, cancellationToken);

        return products
            .SelectMany(p => MapToVariantStocks(p, variantTypes, locationNames))
            .Where(v => variantIdSet.Contains(v.VariantId))
            .OrderBy(v => candidateVariantIds.IndexOf(v.VariantId))
            .ToList();
    }

    private async Task<IkasProductListPage> ListProductsAsync(
        Guid companyId, IkasProductFilter filter, int page, int limit, CancellationToken cancellationToken)
    {
        var variables = new
        {
            id = ToInFilter(filter.Ids),
            sku = ToInFilter(filter.Skus),
            barcodeList = ToInFilter(filter.Barcodes),
            search = filter.Search,
            pagination = new { page, limit }
        };

        var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasProductListData>>(
            companyId, IkasGraphQlQueries.ListProductsQuery, variables, cancellationToken);

        var products = response?.Data?.ListProduct?.Data?
            .Where(p => p.Deleted != true)
            .ToList() ?? [];

        return new IkasProductListPage(products, response?.Data?.ListProduct?.HasNext == true, ToLocationNameMap(response?.Data?.ListStockLocation));
    }

    private async Task<(List<IkasListProduct> Products, Dictionary<string, string> LocationNames)> ListAllProductsAsync(
        Guid companyId, IkasProductFilter filter, CancellationToken cancellationToken)
    {
        var products = new List<IkasListProduct>();
        var locationNames = new Dictionary<string, string>();

        for (var page = 1; page <= MaxProductScanPages; page++)
        {
            var result = await ListProductsAsync(companyId, filter, page, MaxProductPageLimit, cancellationToken);
            products.AddRange(result.Products);
            locationNames = result.LocationNames;

            if (!result.HasNext)
                break;
        }

        return (products, locationNames);
    }

    /// <summary>
    /// Ürünlerde geçen varyant tiplerini (Beden, Renk vb.) değerleriyle birlikte tek istekte çözer.
    /// </summary>
    private Task<Dictionary<string, IkasVariantTypeItem>> GetVariantTypesAsync(
        Guid companyId, IEnumerable<IkasListProduct> products, CancellationToken cancellationToken)
        => GetVariantTypesAsync(companyId, products.Select(p => p.ProductVariantTypes), cancellationToken);

    private async Task<Dictionary<string, IkasVariantTypeItem>> GetVariantTypesAsync(
        Guid companyId, IEnumerable<List<IkasProductVariantTypeRef>?> productVariantTypes, CancellationToken cancellationToken)
    {
        var variantTypeIds = productVariantTypes
            .SelectMany(t => t ?? [])
            .Select(t => t.VariantTypeId)
            .Distinct()
            .ToList();

        if (variantTypeIds.Count == 0)
            return [];

        var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasVariantTypeData>>(
            companyId, IkasGraphQlQueries.ListVariantTypesQuery, new { id = ToInFilter(variantTypeIds) }, cancellationToken);

        return (response?.Data?.ListVariantType ?? [])
            .GroupBy(t => t.Id)
            .ToDictionary(g => g.Key, g => g.First());
    }

    private static object? ToInFilter(IReadOnlyCollection<string>? values)
        => values is { Count: > 0 } ? new { @in = values } : null;

    private static List<string>? ToSingleItemList(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : [value.Trim()];

    private static IEnumerable<IkasVariantStockResponse> MapToVariantStocks(
        IkasListProduct product,
        Dictionary<string, IkasVariantTypeItem> variantTypes,
        Dictionary<string, string> locationNames)
    {
        var productResponse = MapToProductResponse(product, variantTypes, locationNames);

        return productResponse.Variants.Select(v => new IkasVariantStockResponse(
            ProductId: productResponse.Id,
            ProductName: productResponse.Name,
            VariantId: v.Id,
            Sku: v.Sku,
            Barcodes: v.Barcodes,
            VariantName: ToVariantName(v.VariantValues),
            IsActive: v.IsActive,
            SellIfOutOfStock: v.SellIfOutOfStock,
            TotalStock: v.TotalStock,
            Stocks: v.Stocks));
    }

    private static IkasVariantStockResponse FilterByStockLocation(IkasVariantStockResponse variant, string? stockLocationId)
    {
        if (string.IsNullOrWhiteSpace(stockLocationId))
            return variant;

        var stocks = variant.Stocks.Where(s => s.StockLocationId == stockLocationId.Trim()).ToList();
        return variant with { Stocks = stocks, TotalStock = stocks.Sum(s => s.StockCount) };
    }

    private static string? ToVariantName(List<IkasVariantValueResponse> values)
    {
        var parts = values
            .Where(v => !string.IsNullOrWhiteSpace(v.Value))
            .Select(v => string.IsNullOrWhiteSpace(v.Name) ? v.Value! : $"{v.Name}: {v.Value}")
            .ToList();

        return parts.Count == 0 ? null : string.Join(" / ", parts);
    }

    /// <summary>
    /// Tool dışından (controller) çağrıldığında da extension request log bağlamının kurulmasını sağlar.
    /// </summary>
    // ══════════════════════════════════════════════════════════════
    // Müşteri
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Müşterileri listCustomer ile ID, e-posta, telefon veya serbest metin filtresiyle sayfalı listeler.
    /// </summary>
    public Task<IkasCustomerPage> GetCustomersAsync(Guid companyId, IkasCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ExecuteWithLogContextAsync(companyId, "ikas_get_customers", async () =>
        {
            var sanitizedQuery = query with
            {
                CustomerId = NormalizeOptional(query.CustomerId),
                Email = NormalizeOptional(query.Email),
                Phone = NormalizeOptional(query.Phone),
                Search = NormalizeOptional(query.Search),
                Page = NormalizePage(query.Page),
                Limit = Math.Clamp(query.Limit <= 0 ? 20 : query.Limit, 1, MaxCustomerPageLimit)
            };

            var graphQlQuery = IkasGraphQlQueries.BuildListCustomerQuery(sanitizedQuery);
            var response = await RunGraphQlQueryAsync<IkasCustomerResponse>(companyId, graphQlQuery, cancellationToken: cancellationToken);
            var page = response?.Data?.ListCustomer;

            return new IkasCustomerPage(
                page?.Data ?? [],
                page?.HasNext ?? false,
                page?.Page ?? sanitizedQuery.Page,
                page?.Limit ?? sanitizedQuery.Limit,
                page?.Count ?? 0);
        });
    }

    // ══════════════════════════════════════════════════════════════
    // Ham GraphQL
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ham GraphQL sorgusunu çalıştırır; token ve istek logu diğer İkas çağrılarıyla aynı altyapıdan geçer.
    /// </summary>
    public Task<JsonElement?> ExecuteGraphQlAsync(Guid companyId, GraphQlQueryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        GraphQlOperationGuard.Validate(request);

        return ExecuteWithLogContextAsync(companyId, "ikas_graphql", async () =>
        {
            JsonElement response;
            try
            {
                response = await RunGraphQlQueryAsync<JsonElement>(companyId, request.Query, request.Variables, cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                throw AppErrors.ExtensionGraphQlFailed("İkas", ex.Message);
            }

            return response.ValueKind == JsonValueKind.Object
                && response.TryGetProperty("data", out var data)
                && data.ValueKind != JsonValueKind.Null
                    ? data
                    : (JsonElement?)null;
        }, GraphQlOperationGuard.ResolveToolType(request.Query));
    }

    private async Task<T> ExecuteWithLogContextAsync<T>(Guid companyId, string operationName, Func<Task<T>> action, string? toolType = null)
    {
        var isLocalContext = contextAccessor.Current == null;
        if (isLocalContext)
            contextAccessor.Set(companyId, ProviderCode, operationName, toolType);

        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "İkas işlemi başarısız. CompanyId={CompanyId}, Operation={Operation}", companyId, operationName);
            throw;
        }
        finally
        {
            if (isLocalContext)
                contextAccessor.Clear();
        }
    }

    private static IkasProductDetailResponse MapToProductResponse(
        IkasListProduct product,
        Dictionary<string, IkasVariantTypeItem> variantTypes,
        Dictionary<string, string> locationNames)
    {
        var variants = product.Variants?
            .Where(v => v.Deleted != true)
            .Select(v => MapToVariantResponse(v, variantTypes, locationNames))
            .ToList() ?? [];

        return new IkasProductDetailResponse(
            Id: product.Id,
            Name: product.Name,
            Type: product.Type,
            Brand: product.Brand?.Name,
            Categories: product.Categories?.Select(c => c.Name).ToList() ?? [],
            Tags: product.Tags?.Select(t => t.Name).ToList() ?? [],
            TotalStock: variants.Sum(v => v.TotalStock),
            Variants: variants,
            CreatedAt: FromUnixMilliseconds(product.CreatedAt),
            UpdatedAt: FromUnixMilliseconds(product.UpdatedAt));
    }

    private static IkasVariantResponse MapToVariantResponse(
        IkasListVariant variant,
        Dictionary<string, IkasVariantTypeItem> variantTypes,
        Dictionary<string, string> locationNames)
    {
        // Fiyat listesi belirtilmemiş kayıt mağazanın varsayılan fiyatıdır.
        var price = variant.Prices?.FirstOrDefault(p => string.IsNullOrEmpty(p.PriceListId)) ?? variant.Prices?.FirstOrDefault();

        var stocks = variant.Stocks?
            .Select(s => new IkasStockResponse(s.StockLocationId, locationNames.GetValueOrDefault(s.StockLocationId), s.StockCount))
            .ToList() ?? [];

        // Varyant yalnızca değer ID'lerini taşır; adlar varyant tipi tanımından çözülür.
        var variantValues = variant.VariantValueIds?
            .Select(vv =>
            {
                var type = variantTypes.GetValueOrDefault(vv.VariantTypeId);
                var value = type?.Values?.FirstOrDefault(x => x.Id == vv.VariantValueId);
                return new IkasVariantValueResponse(type?.Name, value?.Name);
            })
            .ToList() ?? [];

        return new IkasVariantResponse(
            Id: variant.Id,
            Sku: variant.Sku,
            Barcodes: variant.BarcodeList ?? [],
            IsActive: variant.IsActive ?? false,
            SellIfOutOfStock: variant.SellIfOutOfStock ?? false,
            SellPrice: price?.SellPrice,
            DiscountPrice: price?.DiscountPrice,
            BuyPrice: price?.BuyPrice,
            Currency: price?.CurrencyCode ?? price?.Currency,
            TotalStock: stocks.Sum(s => s.StockCount),
            VariantValues: variantValues,
            Stocks: stocks,
            ImageIds: variant.Images?.OrderBy(i => i.Order).Select(i => i.ImageId).ToList() ?? []);
    }

    private static Dictionary<string, string> ToLocationNameMap(List<IkasStockLocationItem>? locations)
        => (locations ?? [])
            .GroupBy(l => l.Id)
            .ToDictionary(g => g.Key, g => g.First().Name);

    private static DateTime? FromUnixMilliseconds(long? milliseconds)
        => milliseconds is null or 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(milliseconds.Value).UtcDateTime;

    private static int NormalizePage(int page) => page <= 0 ? 1 : page;

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Merkezi GraphQL çalıştırma metodu.
    /// </summary>
    private async Task<T?> RunGraphQlQueryAsync<T>(Guid companyId, string graphQlQuery, object? variables = null, CancellationToken cancellationToken = default)
    {
        var settings = await ResolveConnectionSettingsAsync(companyId, cancellationToken);
        var accessToken = await GetAccessTokenAsync(settings.StoreName, settings.ApiKey, settings.ApiSecret, cancellationToken);

        using var client = CreateGraphQlClient(settings.ApiVersion, accessToken);
        using var request = CreateGraphQlRequest(graphQlQuery, variables);
        var storeName = NormalizeStoreName(settings.StoreName);
        IkasRateLimitHandler.SetStoreName(request, storeName);

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw ToHttpError(response.StatusCode, content, $"İkas API hata: {(int)response.StatusCode} - {content}");

        if (HasGraphQlErrors(content, out var graphQlError, out var errorCode))
        {
            requestLimiter.For(storeName).ReportFailure();
            throw new IkasApiException(graphQlError, statusCode: null, errorCode);
        }

        if (string.IsNullOrWhiteSpace(content))
            return default;

        // Okunamayan yanıt boş sonuç sayılmaz: sayfa sayfa okuyan özet o sayfada durup eksik toplamı tam diye gösterirdi.
        try
        {
            return JsonSerializer.Deserialize<T>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "GraphQL yanıtı deserialized edilemedi. Yanıt: {Content}", content);
            throw new IkasApiException("İkas yanıtı okunamadı; sonuç eksik kalmasın diye işlem durduruldu.", statusCode: null, errorCode: null);
        }
    }

    private async Task<IkasConnectionSettings> ResolveConnectionSettingsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);

        return new IkasConnectionSettings(
            credentials.Require("store_name"),
            credentials.Require("api_key"),
            credentials.Require("api_secret"),
            credentials.Get("api_version") ?? DefaultApiVersion);
    }

    private async Task<string> GetAccessTokenAsync(string storeName, string apiKey, string apiSecret, CancellationToken cancellationToken)
    {
        var owner = (storeName, apiKey);
        if (IsTokenValid(owner)) return _cachedAccessToken;

        await _accessTokenLock.WaitAsync(cancellationToken);
        try
        {
            if (IsTokenValid(owner)) return _cachedAccessToken;

            var normalizedStoreName = NormalizeStoreName(storeName);
            var tokenUrl = $"https://{normalizedStoreName}.myikas.com/api/admin/oauth/token";

            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
            {
                Content = new FormUrlEncodedContent([
                    new("grant_type", "client_credentials"),
                    new("client_id", apiKey.Trim()),
                    new("client_secret", apiSecret.Trim())
                ])
            };
            tokenRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            IkasRateLimitHandler.SetStoreName(tokenRequest, normalizedStoreName);

            // Oturum açma yazma işlemi değildir ve gizli anahtar taşır; loglamasız istemciyle yapılır.
            using var client = httpClientFactory.CreateClient(IkasRateLimitHandler.UnloggedClientName);
            using var tokenResponse = await client.SendAsync(tokenRequest, cancellationToken);
            var tokenContent = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);

            if (!tokenResponse.IsSuccessStatusCode)
                throw ToHttpError(
                    tokenResponse.StatusCode, tokenContent, $"İkas token alınamadı. Status={(int)tokenResponse.StatusCode}, Content={tokenContent}");

            var token = JsonSerializer.Deserialize<IkasAccessTokenResponse>(tokenContent, JsonOptions);
            if (string.IsNullOrWhiteSpace(token?.AccessToken))
                throw new InvalidOperationException("İkas token response okunamadı.");

            _cachedAccessToken = token.AccessToken;
            _cachedAccessTokenOwner = owner;
            _cachedAccessTokenExpiresAtUtc = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Max(0, token.ExpiresIn)) - AccessTokenRefreshSkew;

            return _cachedAccessToken;
        }
        finally
        {
            _accessTokenLock.Release();
        }
    }

    /// <summary>429'un metnini kullanıcıya gösterilmek üzere <see cref="IkasRateLimitHandler"/> yazar; olduğu gibi iletilir.</summary>
    private static IkasApiException ToHttpError(HttpStatusCode statusCode, string content, string message)
        => new(statusCode == HttpStatusCode.TooManyRequests ? content : message, (int)statusCode, errorCode: null);

    private bool IsTokenValid((string StoreName, string ApiKey) owner) =>
        !string.IsNullOrWhiteSpace(_cachedAccessToken) && _cachedAccessTokenOwner == owner && DateTime.UtcNow < _cachedAccessTokenExpiresAtUtc;

    private static HttpRequestMessage CreateGraphQlRequest(string graphQlQuery, object? variables) =>
        new(HttpMethod.Post, string.Empty)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { query = graphQlQuery, variables }), Encoding.UTF8, "application/json")
        };

    private HttpClient CreateGraphQlClient(string apiVersion, string accessToken)
    {
        var normalizedVersion = string.IsNullOrWhiteSpace(apiVersion) ? DefaultApiVersion : apiVersion.Trim().Trim('/');
        var client = httpClientFactory.CreateClient(IkasRateLimitHandler.LoggedClientName);
        client.BaseAddress = new Uri($"https://api.myikas.com/api/{normalizedVersion}/admin/graphql");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static IkasOrderQuery SanitizeQuery(IkasOrderQuery query) =>
        query with
        {
            Page = query.Page <= 0 ? 1 : query.Page,
            Limit = Math.Clamp(query.Limit <= 0 ? 50 : query.Limit, 1, 200),
            OrderNumber = query.OrderNumber?.Trim(),
            CustomerEmail = query.CustomerEmail?.Trim()
        };

    internal static string NormalizeStoreName(string storeName)
    {
        var trimmed = storeName.Trim();
        return trimmed.EndsWith(".myikas.com", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^11]
            : trimmed;
    }

    /// <summary>Yanıtta hata varsa ilk hatanın metni ve (verildiyse) kodu.</summary>
    private static bool HasGraphQlErrors(string content, out string error, out string? errorCode)
    {
        error = string.Empty;
        errorCode = null;
        if (string.IsNullOrWhiteSpace(content)) return false;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array &&
                errors.GetArrayLength() > 0)
            {
                var firstError = errors[0];
                if (firstError.TryGetProperty("extensions", out var extensions) && extensions.ValueKind == JsonValueKind.Object
                    && extensions.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
                    errorCode = code.GetString();
                if (firstError.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                {
                    error = $"İkas GraphQL hata: {msg.GetString()}";
                    return true;
                }
                error = "İkas GraphQL hata döndürdü.";
                return true;
            }
        }
        catch (JsonException) { }

        return false;
    }

    /// <summary>ikas'ın hata cevabı; StatusCode HTTP hatasında, ErrorCode GraphQL hatasında doludur.</summary>
    private sealed class IkasApiException(string message, int? statusCode, string? errorCode) : InvalidOperationException(message)
    {
        public int? StatusCode { get; } = statusCode;
        public string? ErrorCode { get; } = errorCode;
    }

    private sealed record IkasConnectionSettings(string StoreName, string ApiKey, string ApiSecret, string ApiVersion);

    private sealed record IkasAccessTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    // ── GraphQL yanıt modelleri (yalnızca bu serviste kullanılır) ──

    private sealed record IkasGraphQlResponse<T>(T? Data);

    private sealed record IkasProductFilter(
        IReadOnlyCollection<string>? Ids = null,
        IReadOnlyCollection<string>? Skus = null,
        IReadOnlyCollection<string>? Barcodes = null,
        string? Search = null);
    private sealed record IkasProductListPage(List<IkasListProduct> Products, bool HasNext, Dictionary<string, string> LocationNames);

    private sealed record IkasProductListData(IkasListProductPage? ListProduct, List<IkasStockLocationItem>? ListStockLocation);
    private sealed record IkasListProductPage(bool HasNext, List<IkasListProduct>? Data);
    private sealed record IkasListProduct(
        string Id,
        string Name,
        string? Type,
        bool? Deleted,
        long? CreatedAt,
        long? UpdatedAt,
        IkasNamed? Brand,
        List<IkasNamed>? Categories,
        List<IkasNamed>? Tags,
        List<IkasProductVariantTypeRef>? ProductVariantTypes,
        List<IkasListVariant>? Variants);
    private sealed record IkasNamed(string Name);
    private sealed record IkasProductVariantTypeRef(string VariantTypeId);
    private sealed record IkasListVariant(
        string Id,
        string? Sku,
        List<string>? BarcodeList,
        bool? IsActive,
        bool? SellIfOutOfStock,
        bool? Deleted,
        List<IkasListPrice>? Prices,
        List<IkasListStock>? Stocks,
        List<IkasListImage>? Images,
        List<IkasVariantValueRelation>? VariantValueIds);
    private sealed record IkasListPrice(decimal SellPrice, decimal? DiscountPrice, decimal? BuyPrice, string? Currency, string? CurrencyCode, string? PriceListId);
    private sealed record IkasListStock(string StockLocationId, decimal StockCount);
    private sealed record IkasListImage(string ImageId, double Order);
    private sealed record IkasVariantValueRelation(string VariantTypeId, string VariantValueId);

    private sealed record IkasVariantTypeData(List<IkasVariantTypeItem>? ListVariantType);
    private sealed record IkasVariantTypeItem(string Id, string Name, List<IkasVariantTypeValueItem>? Values);
    private sealed record IkasVariantTypeValueItem(string Id, string Name);

    private sealed record IkasStockListData(IkasStockPage? ListProductStockLocation, List<IkasStockLocationItem>? ListStockLocation);
    private sealed record IkasStockPage(bool HasNext, List<IkasStockItem>? Data);
    private sealed record IkasStockItem(string ProductId, string VariantId, decimal StockCount, bool? Deleted);

    private sealed record IkasStockLocationData(List<IkasStockLocationItem>? ListStockLocation);
    private sealed record IkasStockLocationItem(string Id, string Name, string? Type, bool? Deleted);

    private sealed record IkasSaveStocksData(bool? SaveProductStockLocations);
    private sealed record IkasSaveVariantPricesData(bool? SaveVariantPrices);
}
