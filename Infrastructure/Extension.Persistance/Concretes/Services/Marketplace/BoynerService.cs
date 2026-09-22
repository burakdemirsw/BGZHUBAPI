using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;
public class BoynerService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<BoynerService> logger) : IBoynerService
{
    private const string ProviderCode = "boyner";
    private const string DefaultBaseUrl = "https://merchantapi.boyner.com.tr/sapigw";
    private const int MaxProductPageSize = 200;
    private const int MaxPriceAndInventoryItemCount = 1000;
    private const int MaxStockLookupPageCount = 10;
    private const int DefaultProductInfoPageCount = 10;
    // Trendyol sözleşmesindeki page × size ≤ 10.000 sınırı: 200'lük sayfalarla en fazla 50 sayfa.
    private const int MaxProductInfoPageCount = 50;
    private const string CreatedDateQueryType = "CREATED_DATE";
    private const string LastModifiedDateQueryType = "LAST_MODIFIED_DATE";
    private const string CustomersToolName = "boyner_get_customers";

    // Boyner sipariş listesi Trendyol sözleşmesini izler: startDate-endDate aralığı en fazla 2 hafta.
    private static readonly TimeSpan MaxOrderWindow = TimeSpan.FromDays(14);
    private const int CustomerScanPageSize = 200;
    private const int MaxCustomerScanRequests = 40;
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    // Sadece stok güncellenirken fiyatın boş/0 olarak ezilmemesi için null alanlar gövdeye yazılmaz.
    private static readonly JsonSerializerOptions RequestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public Task<BoynerOrderResponse?> GetOrdersAsync(Guid companyId, BoynerOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate > query.EndDate)
            throw new InvalidOperationException("startDate, endDate değerinden büyük olamaz.");

        return ExecuteWithLogContextAsync<BoynerOrderResponse>(
            companyId,
            "boyner_get_orders",
            sellerId => BuildOrdersPath(sellerId, query),
            body: null,
            cancellationToken);
    }

    public Task<BoynerProductResponse?> GetProductsAsync(Guid companyId, BoynerProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 0)
            throw new InvalidOperationException("page 0'dan küçük olamaz.");

        if (query.Size is < 1 or > MaxProductPageSize)
            throw new InvalidOperationException($"size 1 ile {MaxProductPageSize} arasında olmalıdır.");

        ValidateDateRange(query.StartDate, query.EndDate);
        var normalizedQuery = query with { DateQueryType = NormalizeDateQueryType(query.DateQueryType, query.StartDate, query.EndDate) };

        return ExecuteWithLogContextAsync<BoynerProductResponse>(
            companyId,
            "boyner_get_products",
            sellerId => BuildProductsPath(sellerId, normalizedQuery),
            body: null,
            cancellationToken);
    }

    public Task<BoynerProductInfoResponse> GetProductInfoAsync(Guid companyId, BoynerProductInfoQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var barcode = query.Barcode?.Trim();
        var productCode = query.ProductCode?.Trim();
        var hasDateFilter = query.StartDate.HasValue || query.EndDate.HasValue;

        if (string.IsNullOrEmpty(barcode) && string.IsNullOrEmpty(productCode) && !hasDateFilter)
            throw new InvalidOperationException("barcode, productCode veya startDate/endDate alanlarından en az biri zorunludur.");

        ValidateDateRange(query.StartDate, query.EndDate);
        var maxPages = Math.Clamp(query.MaxPages ?? DefaultProductInfoPageCount, 1, MaxProductInfoPageCount);

        // Barkod tek varyantı işaret eder; tarih filtresi yalnızca ürün kodu ve tarih bazlı sorguda uygulanır.
        var dateFilter = new BoynerProductQuery(
            StartDate: query.StartDate,
            EndDate: query.EndDate,
            DateQueryType: NormalizeDateQueryType(query.DateQueryType, query.StartDate, query.EndDate));

        return RunWithLogContextAsync(companyId, "boyner_get_product_info", async () =>
        {
            var result = !string.IsNullOrEmpty(barcode)
                ? await GetAllProductPagesAsync(companyId, new BoynerProductQuery(Barcode: barcode), maxPages, cancellationToken)
                : !string.IsNullOrEmpty(productCode)
                    ? await GetProductsByProductCodeAsync(companyId, productCode, dateFilter, maxPages, cancellationToken)
                    : await GetAllProductPagesAsync(companyId, dateFilter, maxPages, cancellationToken);

            return new BoynerProductInfoResponse(
                barcode,
                productCode,
                query.StartDate,
                query.EndDate,
                result.TotalElements,
                result.IsTruncated,
                result.Products);
        });
    }

    public Task<BoynerProductStockResponse> GetProductStockAsync(Guid companyId, BoynerProductStockQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var barcode = query.Barcode?.Trim();
        var productCode = query.ProductCode?.Trim();

        if (string.IsNullOrEmpty(barcode) && string.IsNullOrEmpty(productCode))
            throw new InvalidOperationException("barcode veya productCode alanlarından en az biri zorunludur.");

        return RunWithLogContextAsync(companyId, "boyner_get_product_stock", async () =>
        {
            var result = !string.IsNullOrEmpty(barcode)
                ? await GetAllProductPagesAsync(companyId, new BoynerProductQuery(Barcode: barcode), MaxStockLookupPageCount, cancellationToken)
                : await GetProductsByProductCodeAsync(companyId, productCode!, new BoynerProductQuery(), MaxStockLookupPageCount, cancellationToken);

            var items = result.Products.Select(MapToStockItem).ToList();
            return new BoynerProductStockResponse(barcode, productCode, items.Sum(item => item.Quantity), items);
        });
    }

    public Task<BoynerBatchRequestResponse?> UpdatePriceAndInventoryAsync(Guid companyId, BoynerPriceAndInventoryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePriceAndInventoryRequest(request);

        var body = new
        {
            items = request.Items.Select(item => new
            {
                barcode = item.Barcode.Trim(),
                quantity = item.Quantity,
                salePrice = item.SalePrice,
                listPrice = item.ListPrice
            })
        };

        return ExecuteWithLogContextAsync<BoynerBatchRequestResponse>(
            companyId,
            "boyner_update_price_and_inventory",
            sellerId => $"/suppliers/{Uri.EscapeDataString(sellerId)}/products/price-and-inventory",
            body,
            cancellationToken);
    }

    public Task<BoynerBatchRequestResultResponse?> GetBatchRequestResultAsync(Guid companyId, string batchRequestId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(batchRequestId))
            throw new InvalidOperationException("batchRequestId zorunludur.");

        return ExecuteWithLogContextAsync<BoynerBatchRequestResultResponse>(
            companyId,
            "boyner_get_batch_request_result",
            sellerId => $"/suppliers/{Uri.EscapeDataString(sellerId)}/products/batch-requests/{Uri.EscapeDataString(batchRequestId.Trim())}",
            body: null,
            cancellationToken);
    }

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// </summary>
    private Task<T?> ExecuteWithLogContextAsync<T>(
        Guid companyId,
        string toolName,
        Func<string, string> pathBuilder,
        object? body,
        CancellationToken cancellationToken)
        => RunWithLogContextAsync(companyId, toolName, () => SendRequestAsync<T>(companyId, pathBuilder, body, cancellationToken));

    /// <summary>
    /// Birden fazla API çağrısı yapan akışlarda tüm isteklerin aynı tool adıyla loglanmasını sağlar.
    /// </summary>
    /// <summary>
    /// Boyner'de müşteri listeleme API'si olmadığından siparişler 2 haftalık pencerelerle taranır ve
    /// müşteri ID, e-posta, ad veya telefon ile eşleşen kayıtlar profil olarak gruplanır.
    /// </summary>
    public Task<MarketplaceCustomerResponse> GetCustomersAsync(Guid companyId, BoynerCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!MarketplaceCustomerAggregator.HasAnyFilter(query.CustomerId, query.Email, query.Name, query.Phone))
            throw AppErrors.MarketplaceCustomerFilterRequired;

        var (startDate, endDate) = MarketplaceCustomerAggregator.ResolveDateRange(query.StartDate, query.EndDate, MaxOrderWindow);
        var maxRequests = MarketplaceCustomerAggregator.ClampMaxRequests(query.MaxRequests, MaxCustomerScanRequests);

        return RunWithLogContextAsync(companyId, CustomersToolName, () =>
            MarketplaceCustomerAggregator.ScanAsync(
                ProviderCode,
                startDate,
                endDate,
                MaxOrderWindow,
                maxRequests,
                query.CustomerId,
                query.Email,
                query.Name,
                query.Phone,
                async (windowStart, windowEnd, page, ct) =>
                {
                    var orderQuery = new BoynerOrderQuery(StartDate: windowStart, EndDate: windowEnd, Page: page, Size: CustomerScanPageSize);
                    var response = await SendRequestAsync<BoynerOrderResponse>(companyId, sellerId => BuildOrdersPath(sellerId, orderQuery), body: null, ct);
                    var orders = response?.Content ?? [];
                    var hasNextPage = orders.Count >= CustomerScanPageSize && page + 1 < (response?.TotalPages ?? 0);

                    return new MarketplaceCustomerPageResult(orders.Select(ToCustomerFact).ToList(), hasNextPage);
                },
                cancellationToken));
    }

    private static MarketplaceCustomerOrderFact ToCustomerFact(BoynerOrder order)
    {
        var address = order.ShipmentAddress;

        return new MarketplaceCustomerOrderFact(
            order.CustomerId?.ToString(CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(order.CustomerFullName) ? address?.FullName : order.CustomerFullName,
            order.CustomerEmail,
            address?.Phone,
            order.OrderNumber,
            MarketplaceCustomerAggregator.FromUnixMilliseconds(order.OrderDate),
            order.TotalPrice,
            order.CurrencyCode,
            address is null
                ? null
                : new MarketplaceCustomerAddress(address.FullName, address.FullAddress ?? address.Address1, address.CityName, address.DistrictName, address.PostalCode, address.Phone));
    }

    private async Task<T> RunWithLogContextAsync<T>(Guid companyId, string toolName, Func<Task<T>> action)
    {
        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await action();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Boyner isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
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
    /// Credential alma, HTTP yetkilendirme ve istek gönderme adımlarını tek noktada birleştirir.
    /// Body verilirse POST, verilmezse GET atılır.
    /// </summary>
    private async Task<T?> SendRequestAsync<T>(Guid companyId, Func<string, string> pathBuilder, object? body, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var sellerId = credentials.Require("seller_id");
        var clientId = credentials.Get("client_id") ?? credentials.Get("api_key");
        var clientSecret = credentials.Get("client_secret") ?? credentials.Get("api_secret");

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException("client_id/client_secret veya api_key/api_secret ayarları zorunludur.");

        var baseUrl = credentials.Get("base_url") ?? credentials.Get("siteurl") ?? DefaultBaseUrl;
        var userAgent = credentials.Get("user_agent") ?? $"{sellerId} - SelfIntegration";

        using var client = httpClientFactory.CreateClient("extension-http-logger");
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        var endpoint = $"{NormalizeBaseUrl(baseUrl)}{pathBuilder(sellerId)}";
        using var response = body is null
            ? await client.GetAsync(endpoint, cancellationToken)
            : await client.PostAsJsonAsync(endpoint, body, RequestJsonOptions, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Boyner API hata: {(int)response.StatusCode} - {content}");

        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<T>(content, JsonOptions);
    }

    /// <summary>
    /// Satıcılar "ürün kodu" olarak model kodunu (productMainId) ya da varyant kodunu (stockCode) kullanabildiği için
    /// önce model kodu, sonuç yoksa stok kodu denenir.
    /// </summary>
    private async Task<ProductPageScan> GetProductsByProductCodeAsync(
        Guid companyId,
        string productCode,
        BoynerProductQuery baseFilter,
        int maxPages,
        CancellationToken cancellationToken)
    {
        var result = await GetAllProductPagesAsync(companyId, baseFilter with { ProductMainId = productCode }, maxPages, cancellationToken);
        if (result.Products.Count > 0)
            return result;

        return await GetAllProductPagesAsync(companyId, baseFilter with { StockCode = productCode }, maxPages, cancellationToken);
    }

    /// <summary>
    /// Bir model kodunun varyantları veya bir tarih aralığının ürünleri tek sayfaya sığmayabileceği için
    /// sayfalar <paramref name="maxPages"/> sınırına kadar gezilir; sınıra takılırsa sonuç kesik işaretlenir.
    /// </summary>
    private async Task<ProductPageScan> GetAllProductPagesAsync(Guid companyId, BoynerProductQuery filter, int maxPages, CancellationToken cancellationToken)
    {
        var products = new List<BoynerProduct>();
        var totalElements = 0;
        var totalPages = 0;

        for (var page = 0; page < maxPages; page++)
        {
            var pageQuery = filter with { Page = page, Size = MaxProductPageSize };
            var response = await SendRequestAsync<BoynerProductResponse>(
                companyId,
                sellerId => BuildProductsPath(sellerId, pageQuery),
                body: null,
                cancellationToken);

            if (response is null || response.Content.Count == 0)
                break;

            products.AddRange(response.Content);
            totalElements = response.TotalElements ?? products.Count;
            totalPages = response.TotalPages ?? 0;

            if (page + 1 >= totalPages)
                break;
        }

        return new ProductPageScan(products, Math.Max(totalElements, products.Count), totalPages > maxPages);
    }

    private sealed record ProductPageScan(List<BoynerProduct> Products, int TotalElements, bool IsTruncated);

    private static void ValidateDateRange(DateTime? startDate, DateTime? endDate)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
            throw new InvalidOperationException("startDate, endDate değerinden büyük olamaz.");
    }

    /// <summary>
    /// Tarih filtresi yoksa tür gönderilmez; varsa oluşturma tarihi varsayılandır.
    /// </summary>
    private static string? NormalizeDateQueryType(string? dateQueryType, DateTime? startDate, DateTime? endDate)
    {
        if (!startDate.HasValue && !endDate.HasValue)
            return null;

        var normalized = dateQueryType?.Trim().ToUpperInvariant();
        return normalized switch
        {
            null or "" or CreatedDateQueryType => CreatedDateQueryType,
            LastModifiedDateQueryType => LastModifiedDateQueryType,
            _ => throw new InvalidOperationException($"dateQueryType {CreatedDateQueryType} veya {LastModifiedDateQueryType} olmalıdır.")
        };
    }

    private static BoynerProductStockItem MapToStockItem(BoynerProduct product) => new(
        product.Barcode,
        product.StockCode,
        product.ProductMainId,
        product.Title,
        product.Color,
        product.Size,
        product.Quantity ?? 0,
        product.SalePrice,
        product.ListPrice,
        product.IsOnSale ?? false);

    private static void ValidatePriceAndInventoryRequest(BoynerPriceAndInventoryRequest request)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new InvalidOperationException("items en az bir satır içermelidir.");

        if (request.Items.Count > MaxPriceAndInventoryItemCount)
            throw new InvalidOperationException($"items en fazla {MaxPriceAndInventoryItemCount} adet olabilir.");

        foreach (var item in request.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Barcode))
                throw new InvalidOperationException("Her satırda barcode zorunludur.");

            if (item.Quantity < 0)
                throw new InvalidOperationException($"{item.Barcode} için quantity negatif olamaz.");

            if (item.SalePrice is <= 0 || item.ListPrice is <= 0)
                throw new InvalidOperationException($"{item.Barcode} için fiyatlar 0'dan büyük olmalıdır.");

            if (item.SalePrice > item.ListPrice)
                throw new InvalidOperationException($"{item.Barcode} için salePrice, listPrice değerinden büyük olamaz.");
        }

        var duplicateBarcode = request.Items
            .GroupBy(item => item.Barcode.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)?.Key;

        if (duplicateBarcode is not null)
            throw new InvalidOperationException($"{duplicateBarcode} barkodu istekte birden fazla kez geçiyor.");
    }

    private static string BuildOrdersPath(string sellerId, BoynerOrderQuery query)
    {
        var queryParams = new List<string>
        {
            $"page={Math.Max(0, query.Page)}",
            $"size={(query.Size <= 0 ? 50 : query.Size)}"
        };

        AddIfNotEmpty(queryParams, "orderNumber", query.OrderNumber);
        AddIfNotEmpty(queryParams, "shipmentPackageStatus", query.Status);

        if (query.StartDate.HasValue)
            queryParams.Add($"startDate={ToUnixTimeMilliseconds(query.StartDate.Value)}");

        if (query.EndDate.HasValue)
            queryParams.Add($"endDate={ToUnixTimeMilliseconds(query.EndDate.Value)}");

        return $"/suppliers/{Uri.EscapeDataString(sellerId)}/orders?{string.Join("&", queryParams)}";
    }

    private static string BuildProductsPath(string sellerId, BoynerProductQuery query)
    {
        var queryParams = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(queryParams, "barcode", query.Barcode);
        AddIfNotEmpty(queryParams, "stockCode", query.StockCode);
        AddIfNotEmpty(queryParams, "productMainId", query.ProductMainId);
        AddIfHasValue(queryParams, "approved", query.IsApproved);
        AddIfHasValue(queryParams, "onSale", query.IsOnSale);
        AddIfHasValue(queryParams, "archived", query.IsArchived);
        AddIfNotEmpty(queryParams, "dateQueryType", query.DateQueryType);

        if (query.StartDate.HasValue)
            queryParams.Add($"startDate={ToUnixTimeMilliseconds(query.StartDate.Value)}");

        if (query.EndDate.HasValue)
            queryParams.Add($"endDate={ToUnixTimeMilliseconds(query.EndDate.Value)}");

        return $"/suppliers/{Uri.EscapeDataString(sellerId)}/products?{string.Join("&", queryParams)}";
    }

    private static void AddIfNotEmpty(List<string> parts, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parts.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static void AddIfHasValue(List<string> parts, string key, bool? value)
    {
        if (value.HasValue)
            parts.Add($"{key}={(value.Value ? "true" : "false")}");
    }

    private static string NormalizeBaseUrl(string baseUrl)
    {
        var normalized = string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = $"https://{normalized}";
        }

        return normalized.TrimEnd('/');
    }

    private static long ToUnixTimeMilliseconds(DateTime dateTime) =>
        new DateTimeOffset(dateTime, TurkeyOffset).ToUnixTimeMilliseconds();
}
