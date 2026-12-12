using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Extension.Persistance.Concretes.Services.Website.GraphQl;

namespace Extension.Persistance.Concretes.Services.Website;
/// <summary>
/// Shopify için temel select (okuma) operasyonları.
/// </summary>
public class ShopifyService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<ShopifyService> logger) : IShopifyService
{
    private const string ProviderCode = "shopify";
    private const string GetOrdersToolName = "shopify_get_orders";
    private const string GetOrderListToolName = "shopify_get_order_list";
    private const string GetProductsToolName = "shopify_get_products";
    private const string GetStockToolName = "shopify_get_stock";
    private const string GetCustomersToolName = "shopify_get_customers";
    private const string GraphQlToolName = "shopify_graphql";
    private const string CustomerGidPrefix = "gid://shopify/Customer/";

    // Müşteri alanları görece dar olduğundan sipariş listesinden daha büyük sayfa kullanılabilir.
    private const int MaxCustomerPageSize = 50;

    // Shopify tek sorgu maliyet limiti 1000 puan; iç içe bağlantılarla bu sınırın altında kalmak için.
    private const int MaxPageSize = 25;
    private const int MaxStockPageSize = 50;

    // Detaylı ürün sorgusu ürün başına ~105 puan (50 varyant + seçenekler) tuttuğundan sayfa küçük tutulur.
    private const int MaxProductDetailPageSize = 5;
    private const int MaxProductLookupPages = 10;

    // Sipariş alanları ürünlere göre daha geniş olduğundan sayfa başına maliyet için daha küçük tutulur.
    private const int MaxOrderPageSize = 10;

    private const string MatchTypeBarcode = "barcode";
    private const string MatchTypeProductCode = "product_code";
    private const string MatchTypeProductCodePrefix = "product_code_prefix";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Shopify siparişini veritabanı ID'si veya Sipariş Numarası (örn: 4923) ile getirir.
    /// </summary>
    public async Task<ShopifyOrder?> GetOrdersAsync(Guid companyId, ShopifyOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.OrderId);

        return await ExecuteSelectAsync(companyId, GetOrdersToolName, "sipariş", async () =>
        {
            var graphQlQuery = ShopifyGraphQlQueries.BuildOrderByIdQuery(SanitizeQuery(query));
            var content = await RunGraphQlQueryAsync(companyId, graphQlQuery, null, cancellationToken);
            return content is null ? null : ExtractOrderFromResponse(content);
        });
    }

    /// <summary>
    /// Siparişleri tarih/durum filtresi ve cursor sayfalama ile listeler. Uygulama 60 günden eski siparişleri
    /// yalnızca read_all_orders yetkisi varsa görebilir.
    /// </summary>
    public async Task<ShopifyOrderPage?> GetOrderListAsync(Guid companyId, ShopifyOrderListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.ShopifyInvalidRequest("startDate, endDate değerinden büyük olamaz.");

        return await ExecuteSelectAsync(companyId, GetOrderListToolName, "sipariş listesi", async () =>
        {
            var variables = new
            {
                first = Math.Clamp(query.Limit, 1, MaxOrderPageSize),
                after = string.IsNullOrWhiteSpace(query.After) ? null : query.After.Trim(),
                query = ShopifyGraphQlQueries.BuildOrderListSearchQuery(query)
            };

            var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.Orders, variables, cancellationToken);
            var orders = content is null ? null : ExtractData<ShopifyNodes<ShopifyOrder>>(content, "orders");
            if (orders is null)
                return null;

            return new ShopifyOrderPage(
                orders.Nodes ?? [],
                orders.PageInfo?.HasNextPage ?? false,
                orders.PageInfo?.EndCursor);
        });
    }

    /// <summary>
    /// Shopify ürünlerini arama filtresi ve cursor sayfalama ile listeler.
    /// </summary>
    public async Task<ShopifyProductPage?> GetProductsAsync(Guid companyId, ShopifyProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return await ExecuteSelectAsync(companyId, GetProductsToolName, "ürün", async () =>
        {
            var variables = new
            {
                first = Math.Clamp(query.Limit, 1, MaxPageSize),
                after = string.IsNullOrWhiteSpace(query.After) ? null : query.After.Trim(),
                query = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim()
            };

            var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.Products, variables, cancellationToken);
            var products = content is null ? null : ExtractData<ShopifyNodes<ShopifyProduct>>(content, "products");
            if (products is null)
                return null;

            return new ShopifyProductPage(
                products.Nodes ?? [],
                products.PageInfo?.HasNextPage ?? false,
                products.PageInfo?.EndCursor);
        });
    }

    /// <summary>
    /// Ürün koduna (varyant SKU) uyan ürün kartlarını tüm varyantlarıyla getirir.
    /// Tam eşleşme yoksa kod model kodu kabul edilip SKU öneki ile tekrar aranır.
    /// </summary>
    public async Task<IReadOnlyList<ShopifyProduct>?> GetProductsByProductCodeAsync(Guid companyId, string productCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            throw AppErrors.ShopifyInvalidRequest("productCode zorunludur.");

        return await ExecuteSelectAsync(companyId, GetProductsToolName, "ürün koduna göre ürün", async () =>
        {
            var exactSearch = ShopifyGraphQlQueries.BuildProductSkuSearchQuery(productCode);
            var products = await SearchAllProductDetailsAsync(companyId, exactSearch, cancellationToken);
            if (products.Count > 0)
                return products;

            var prefixSearch = ShopifyGraphQlQueries.BuildStockPrefixSearchQuery(productCode);
            return prefixSearch is null
                ? products
                : await SearchAllProductDetailsAsync(companyId, prefixSearch, cancellationToken);
        });
    }

    /// <summary>
    /// Barkoda uyan ürün kartını tüm varyantlarıyla getirir.
    /// </summary>
    public async Task<IReadOnlyList<ShopifyProduct>?> GetProductsByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw AppErrors.ShopifyInvalidRequest("barcode zorunludur.");

        return await ExecuteSelectAsync(companyId, GetProductsToolName, "barkoda göre ürün", async () =>
            await SearchAllProductDetailsAsync(companyId, ShopifyGraphQlQueries.BuildProductBarcodeSearchQuery(barcode), cancellationToken));
    }

    /// <summary>
    /// Güncellenme veya oluşturulma tarihine göre ürün kartlarını tüm varyantlarıyla, cursor sayfalama ile getirir.
    /// </summary>
    public async Task<ShopifyProductPage?> GetProductsByDateRangeAsync(Guid companyId, ShopifyProductDateRangeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!query.StartDate.HasValue && !query.EndDate.HasValue)
            throw AppErrors.ShopifyInvalidRequest("Tarih bazlı ürün sorgusu için startDate veya endDate zorunludur.");

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            throw AppErrors.ShopifyInvalidRequest("startDate, endDate değerinden büyük olamaz.");

        return await ExecuteSelectAsync(companyId, GetProductsToolName, "tarihe göre ürün", async () =>
        {
            var (products, pageInfo) = await GetProductDetailPageAsync(
                companyId,
                ShopifyGraphQlQueries.BuildProductDateSearchQuery(query),
                ShopifyGraphQlQueries.ProductSortKey(query.DateField),
                Math.Clamp(query.Limit, 1, MaxProductDetailPageSize),
                query.After,
                cancellationToken);

            return new ShopifyProductPage(products, pageInfo?.HasNextPage ?? false, pageInfo?.EndCursor);
        });
    }

    /// <summary>
    /// Arama filtresine uyan tüm ürünleri sayfalar. Kod/barkod araması birkaç ürün döndürdüğünden
    /// sayfa sınırı yalnızca çok geniş bir önek aramasının isteği uzatmaması içindir.
    /// </summary>
    private async Task<List<ShopifyProduct>> SearchAllProductDetailsAsync(Guid companyId, string searchQuery, CancellationToken cancellationToken)
    {
        var products = new List<ShopifyProduct>();
        string? after = null;

        for (var page = 0; page < MaxProductLookupPages; page++)
        {
            var (pageProducts, pageInfo) = await GetProductDetailPageAsync(
                companyId, searchQuery, ShopifyGraphQlQueries.ProductSortKey(ShopifyProductDateField.Updated),
                MaxProductDetailPageSize, after, cancellationToken);

            products.AddRange(pageProducts);
            if (pageInfo is not { HasNextPage: true, EndCursor: not null })
                break;

            after = pageInfo.EndCursor;
        }

        return products;
    }

    /// <summary>
    /// Detaylı ürün sayfasını çeker ve 50'den fazla varyantı olan ürünlerin kalan varyantlarını tamamlar.
    /// Eksik varyantla dönmek WMS'te yarım ürün kartı açacağından sayfa hatası istisna olarak yukarı taşınır.
    /// </summary>
    private async Task<(List<ShopifyProduct> Products, ShopifyPageInfo? PageInfo)> GetProductDetailPageAsync(
        Guid companyId,
        string searchQuery,
        string sortKey,
        int first,
        string? after,
        CancellationToken cancellationToken)
    {
        var variables = new
        {
            first,
            after = string.IsNullOrWhiteSpace(after) ? null : after.Trim(),
            query = searchQuery,
            sortKey
        };

        var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.ProductDetails, variables, cancellationToken)
            ?? throw new InvalidOperationException("Shopify ürün detay sorgusu başarısız.");

        var page = ExtractData<ShopifyNodes<ShopifyProduct>>(content, "products");
        var products = new List<ShopifyProduct>();
        foreach (var product in page?.Nodes ?? [])
            products.Add(await CompleteVariantsAsync(companyId, product, cancellationToken));

        return (products, page?.PageInfo);
    }

    private async Task<ShopifyProduct> CompleteVariantsAsync(Guid companyId, ShopifyProduct product, CancellationToken cancellationToken)
    {
        var pageInfo = product.Variants?.PageInfo;
        if (pageInfo is not { HasNextPage: true, EndCursor: not null } || string.IsNullOrWhiteSpace(product.Id))
            return product;

        var variants = new List<ShopifyProductVariant>(product.Variants?.Nodes ?? []);
        var after = pageInfo.EndCursor;

        while (after is not null)
        {
            var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.ProductVariantsPage, new { id = product.Id, after }, cancellationToken)
                ?? throw new InvalidOperationException($"Shopify ürün varyantları alınamadı. ProductId={product.Id}");

            var page = ExtractData<ShopifyVariantsHolder>(content, "product")?.Variants;
            variants.AddRange(page?.Nodes ?? []);
            after = page?.PageInfo is { HasNextPage: true, EndCursor: not null } next ? next.EndCursor : null;
        }

        return product with { Variants = new ShopifyNodes<ShopifyProductVariant> { Nodes = variants } };
    }

    // product(id) { variants { ... } } yanıtının yalnızca varyant bağlantısını okumak için.
    private sealed record ShopifyVariantsHolder
    {
        [System.Text.Json.Serialization.JsonPropertyName("variants")]
        public ShopifyNodes<ShopifyProductVariant>? Variants { get; init; }
    }

    /// <summary>
    /// Barkod veya ürün koduna göre varyantların lokasyon bazlı stok bilgisini çeker.
    /// Ürün kodunda tam eşleşme yoksa kod model kodu kabul edilip SKU öneki ile tekrar aranır.
    /// </summary>
    public async Task<IReadOnlyList<ShopifyStockResponse>?> GetStockAsync(Guid companyId, ShopifyStockQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!query.HasFilter)
            throw new ArgumentException("Stok sorgusu için barcode veya productCode zorunludur.", nameof(query));

        return await ExecuteSelectAsync(companyId, GetStockToolName, "stok", async () =>
        {
            var first = Math.Clamp(query.Limit, 1, MaxStockPageSize);

            var exactSearch = ShopifyGraphQlQueries.BuildStockExactSearchQuery(query);
            var variants = await SearchVariantsAsync(companyId, exactSearch, first, cancellationToken);
            if (variants is null)
                return null;

            if (variants.Count > 0)
                return (IReadOnlyList<ShopifyStockResponse>)variants
                    .Select(v => MapToStockResponse(v, ResolveExactMatchType(v, query)))
                    .ToList();

            var prefixSearch = ShopifyGraphQlQueries.BuildStockPrefixSearchQuery(query.ProductCode);
            if (prefixSearch is null)
                return [];

            var prefixVariants = await SearchVariantsAsync(companyId, prefixSearch, first, cancellationToken);
            return prefixVariants?
                .Select(v => MapToStockResponse(v, MatchTypeProductCodePrefix))
                .ToList();
        });
    }

    private async Task<List<ShopifyProductVariant>?> SearchVariantsAsync(
        Guid companyId,
        string searchQuery,
        int first,
        CancellationToken cancellationToken)
    {
        var variables = new { first, query = searchQuery };
        var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.Stock, variables, cancellationToken);
        if (content is null)
            return null;

        return ExtractData<ShopifyNodes<ShopifyProductVariant>>(content, "productVariants")?.Nodes ?? [];
    }

    private static string ResolveExactMatchType(ShopifyProductVariant variant, ShopifyStockQuery query) =>
        !string.IsNullOrWhiteSpace(query.Barcode)
        && string.Equals(variant.Barcode?.Trim(), query.Barcode.Trim(), StringComparison.OrdinalIgnoreCase)
            ? MatchTypeBarcode
            : MatchTypeProductCode;

    private static ShopifyStockResponse MapToStockResponse(ShopifyProductVariant variant, string matchType)
    {
        var locations = (variant.InventoryItem?.InventoryLevels?.Nodes ?? [])
            .Select(level => new ShopifyLocationStockResponse(
                level.Location?.Id,
                level.Location?.Name,
                GetQuantity(level, "available"),
                GetQuantity(level, "on_hand"),
                GetQuantity(level, "committed"),
                GetQuantity(level, "incoming")))
            .ToList();

        return new ShopifyStockResponse(
            VariantId: variant.Id ?? string.Empty,
            ProductId: variant.Product?.Id,
            ProductTitle: variant.Product?.Title,
            VariantTitle: variant.Title,
            ProductCode: variant.Sku,
            Barcode: variant.Barcode,
            Price: variant.Price,
            IsTracked: variant.InventoryItem?.IsTracked ?? false,
            // Lokasyon kırılımı 10 ile sınırlı; toplam için Shopify'ın hesapladığı değer esas alınır.
            TotalAvailable: variant.InventoryQuantity ?? locations.Sum(l => l.Available),
            MatchType: matchType,
            Locations: locations);
    }

    private static int GetQuantity(ShopifyInventoryLevel level, string name) =>
        level.Quantities?.FirstOrDefault(q => q.Name == name)?.Quantity ?? 0;

    /// <summary>
    /// Request log context'ini yönetir; select hatalarını loglayıp null döner ki AI akışı kesilmesin.
    /// </summary>
    /// <summary>
    /// Shopify müşterilerini ID ile tekil veya arama filtreleriyle cursor sayfalama ile listeler.
    /// </summary>
    public async Task<ShopifyCustomerPage?> GetCustomersAsync(Guid companyId, ShopifyCustomerQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var customerGid = ResolveCustomerGid(query.CustomerId);
        if (!string.IsNullOrWhiteSpace(query.CustomerId) && customerGid is null)
            throw AppErrors.ShopifyInvalidRequest("customerId sayısal ID veya gid://shopify/Customer/{id} biçiminde olmalıdır.");

        return await ExecuteSelectAsync(companyId, GetCustomersToolName, "müşteri", async () =>
        {
            if (customerGid is not null)
            {
                var singleContent = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.CustomerById, new { id = customerGid }, cancellationToken);
                var customer = singleContent is null ? null : ExtractData<ShopifyCustomerDetail>(singleContent, "customer");
                return new ShopifyCustomerPage(customer is null ? [] : [customer], false, null);
            }

            var variables = new
            {
                first = Math.Clamp(query.Limit <= 0 ? 10 : query.Limit, 1, MaxCustomerPageSize),
                after = string.IsNullOrWhiteSpace(query.After) ? null : query.After.Trim(),
                query = ShopifyGraphQlQueries.BuildCustomerSearchQuery(query)
            };

            var content = await RunGraphQlQueryAsync(companyId, ShopifyGraphQlQueries.Customers, variables, cancellationToken);
            var customers = content is null ? null : ExtractData<ShopifyNodes<ShopifyCustomerDetail>>(content, "customers");
            if (customers is null)
                return null;

            return new ShopifyCustomerPage(
                customers.Nodes ?? [],
                customers.PageInfo?.HasNextPage ?? false,
                customers.PageInfo?.EndCursor);
        });
    }

    // Sayısal ID veya tam GID kabul edilir; başka biçimler tekil sorguya çevrilemez.
    private static string? ResolveCustomerGid(string? customerId)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            return null;

        var trimmed = customerId.Trim();
        if (trimmed.StartsWith(CustomerGidPrefix, StringComparison.OrdinalIgnoreCase))
            return trimmed;

        return trimmed.All(char.IsDigit) ? $"{CustomerGidPrefix}{trimmed}" : null;
    }

    /// <summary>
    /// Ham GraphQL sorgusunu çalıştırır. Select metodlarından farklı olarak hata yutulmaz: çağıran sorgusunun
    /// neden başarısız olduğunu (GraphQL hata mesajı) görmelidir.
    /// </summary>
    public async Task<JsonElement?> ExecuteGraphQlAsync(Guid companyId, GraphQlQueryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        GraphQlOperationGuard.Validate(request);

        var isLocalContext = contextAccessor.Current == null;
        if (isLocalContext)
            contextAccessor.Set(companyId, ProviderCode, GraphQlToolName, GraphQlOperationGuard.ResolveToolType(request.Query));

        try
        {
            var (isSuccess, content, errorMessage) = await SendGraphQlAsync(companyId, request.Query, request.Variables, cancellationToken);
            if (!isSuccess)
                throw AppErrors.ExtensionGraphQlFailed("Shopify", errorMessage ?? "Bilinmeyen hata.");

            if (string.IsNullOrWhiteSpace(content))
                return null;

            using var document = JsonDocument.Parse(content);
            return document.RootElement.TryGetProperty("data", out var data) && data.ValueKind != JsonValueKind.Null
                ? data.Clone()
                : null;
        }
        finally
        {
            if (isLocalContext)
                contextAccessor.Clear();
        }
    }

    private async Task<T?> ExecuteSelectAsync<T>(Guid companyId, string toolName, string operationLabel, Func<Task<T?>> action)
        where T : class
    {
        // Tool router context'i zaten açtıysa ona dokunulmaz; sadece doğrudan çağrılarda burada açılıp kapanır.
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
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Shopify {Operation} select başarısız. CompanyId={CompanyId}", operationLabel, companyId);
            return null;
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
    /// Merkezi GraphQL istek ve hata yönetimi metodu. Başarısızlıkta loglar ve null döner.
    /// </summary>
    private async Task<string?> RunGraphQlQueryAsync(
        Guid companyId,
        string graphQlQuery,
        object? variables,
        CancellationToken cancellationToken)
    {
        var (isSuccess, content, errorMessage) = await SendGraphQlAsync(companyId, graphQlQuery, variables, cancellationToken);
        if (isSuccess)
            return content;

        logger.LogError("Shopify GraphQL isteği başarısız. CompanyId={CompanyId}, Error={Error}", companyId, errorMessage);
        return null;
    }

    private async Task<(bool IsSuccess, string Content, string? ErrorMessage)> SendGraphQlAsync(
        Guid companyId,
        string graphQlQuery,
        object? variables,
        CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var shop = credentials.Require("shop");
        var accessToken = credentials.Require("access_token");
        var apiVersion = credentials.Require("api_version");

        using var client = CreateClient(shop, accessToken, apiVersion);

        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { query = graphQlQuery, variables }),
                Encoding.UTF8,
                "application/json")
        };

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            return (false, content, $"Shopify API hata: {(int)response.StatusCode} - {content}");

        if (HasGraphQlErrors(content, out var graphQlError))
            return (false, content, graphQlError);

        return (true, content, null);
    }

    private HttpClient CreateClient(string shop, string accessToken, string apiVersion)
    {
        var normalizedShop = shop.Trim();
        if (!normalizedShop.Contains('.', StringComparison.Ordinal))
            normalizedShop = $"{normalizedShop}.myshopify.com";

        var normalizedVersion = apiVersion.Trim().Trim('/');

        var client = httpClientFactory.CreateClient("extension-http-logger");
        client.BaseAddress = new Uri($"https://{normalizedShop}/admin/api/{normalizedVersion}/graphql.json");
        client.DefaultRequestHeaders.Add("X-Shopify-Access-Token", accessToken.Trim());
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return client;
    }

    private static ShopifyOrderQuery SanitizeQuery(ShopifyOrderQuery query)
    {
        return query with
        {
            OrderId = query.OrderId?.Trim() ?? string.Empty,
            Limit = 1
        };
    }

    private static ShopifyOrder? ExtractOrderFromResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement.GetProperty("data");

            // 1. order(id: ...) yanıtı geldiyse
            if (root.TryGetProperty("order", out var orderElement) && orderElement.ValueKind != JsonValueKind.Null)
            {
                return JsonSerializer.Deserialize<ShopifyOrder>(orderElement.GetRawText(), JsonOptions);
            }

            // 2. orders(query: "name:#4923") yanıtı geldiyse
            if (root.TryGetProperty("orders", out var ordersElement) &&
                ordersElement.TryGetProperty("nodes", out var nodesElement) &&
                nodesElement.ValueKind == JsonValueKind.Array &&
                nodesElement.GetArrayLength() > 0)
            {
                return JsonSerializer.Deserialize<ShopifyOrder>(nodesElement[0].GetRawText(), JsonOptions);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static T? ExtractData<T>(string content, string propertyName) where T : class
    {
        if (string.IsNullOrWhiteSpace(content))
            return null;

        using var doc = JsonDocument.Parse(content);
        if (!doc.RootElement.TryGetProperty("data", out var data)
            || !data.TryGetProperty(propertyName, out var element)
            || element.ValueKind == JsonValueKind.Null)
            return null;

        return element.Deserialize<T>(JsonOptions);
    }

    private static bool HasGraphQlErrors(string content, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(content)) return false;

        try
        {
            using var document = JsonDocument.Parse(content);
            if (!document.RootElement.TryGetProperty("errors", out var errorsElement) || errorsElement.ValueKind != JsonValueKind.Array)
                return false;

            var messages = new List<string>();
            foreach (var item in errorsElement.EnumerateArray())
            {
                if (item.TryGetProperty("message", out var msgElement) && msgElement.ValueKind == JsonValueKind.String)
                {
                    var msg = msgElement.GetString();
                    if (!string.IsNullOrWhiteSpace(msg))
                        messages.Add(msg);
                }
            }

            if (messages.Count == 0)
                return false;

            error = $"Shopify GraphQL hatası: {string.Join("; ", messages)}";
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}