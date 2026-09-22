using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;
/// <summary>
/// Modanisa sipariş ve ürün okuma, fiyat ve stok güncelleme operasyonları.
/// </summary>
public class ModanisaService : IModanisaService
{
    private const string ProviderCode = "modanisa";
    private const string OrdersToolName = "modanisa_get_orders";
    private const string ProductsToolName = "modanisa_get_products";
    private const string UpdatePriceToolName = "modanisa_update_price";
    private const string UpdateStockToolName = "modanisa_update_stock";
    private const string DefaultBaseUrl = "https://marketplace.modanisa.com/api/marketplace";
    private const string SelfIntegrationName = "SelfIntegration";
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";
    private const string TurkeyTimeZoneId = "Europe/Istanbul";
    private static readonly TimeSpan MaxOrderDateRange = TimeSpan.FromDays(7);

    private static readonly string[] PaymentStatuses = ["approved", "pending", "rejected"];
    private static readonly string[] OrderDateTypes = ["order", "payment"];
    private static readonly string[] SortDirections = ["ASC", "DESC"];
    private static readonly string[] ProductTypes = ["api", "all"];

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<ModanisaService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public ModanisaService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<ModanisaService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Modanisa siparişlerini GET /orderListV2 ile getirir. Tarih verilmezse son 7 gün sorgulanır.
    /// </summary>
    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, ModanisaOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (startDate, endDate) = ResolveOrderDateRange(query.StartDateTime, query.EndDateTime);
        var validationError = ValidateOrderQuery(query, startDate, endDate);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, OrdersToolName, validationError));

        var parameters = new Dictionary<string, object>
        {
            ["startDateTime"] = FormatDate(startDate),
            ["endDateTime"] = FormatDate(endDate),
            ["page"] = query.Page,
            ["size"] = query.Size
        };
        AddIfPresent(parameters, "orderId", query.OrderId);
        AddIfPresent(parameters, "paymentStatus", query.PaymentStatus?.Trim().ToLowerInvariant());
        AddIfPresent(parameters, "dateType", query.DateType?.Trim().ToLowerInvariant());
        AddIfPresent(parameters, "sort", query.Sort?.Trim().ToUpperInvariant());

        return ExecuteWithLogContextAsync(companyId, HttpMethod.Get, "orderListV2", parameters, OrdersToolName, TryResolveOrderCount, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Modanisa'ya gönderilen ürünleri GET /products/filter ile getirir.
    /// </summary>
    public Task<MarketplaceToolResult> GetProductsAsync(Guid companyId, ModanisaProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidateProductQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ProductsToolName, validationError));

        var parameters = new Dictionary<string, object>
        {
            ["page"] = query.Page,
            ["size"] = query.Size
        };
        AddIfPresent(parameters, "product_id", query.ProductId?.Trim());
        AddIfPresent(parameters, "barcode", query.Barcode?.Trim());
        AddIfPresent(parameters, "request_id", query.RequestId);
        AddIfPresent(parameters, "start_date", query.StartDate.HasValue ? FormatDate(query.StartDate.Value) : null);
        AddIfPresent(parameters, "end_date", query.EndDate.HasValue ? FormatDate(query.EndDate.Value) : null);
        AddIfPresent(parameters, "approve", query.Approve);
        AddIfPresent(parameters, "product_type", query.ProductType?.Trim().ToLowerInvariant());

        return ExecuteWithLogContextAsync(companyId, HttpMethod.Get, "products/filter", parameters, ProductsToolName, TryResolveProductCount, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // Fiyat & stok
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Fiyatları POST /updateProductPrice ile günceller; Modanisa işlemi kuyruğa alıp batchId döner.
    /// </summary>
    public Task<MarketplaceToolResult> UpdatePriceAsync(Guid companyId, ModanisaUpdatePriceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        var validationError = ValidatePriceItems(items);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, UpdatePriceToolName, validationError));

        var products = items.Select(item =>
        {
            var product = CreateProductIdentifier(item.VariantId, item.Barcode);
            product["price"] = item.Price!.Value;
            AddIfPresent(product, "old_price", item.OldPrice);
            return product;
        }).ToList();

        var body = new Dictionary<string, object> { ["Products"] = products };
        return ExecuteWithLogContextAsync(companyId, HttpMethod.Post, "updateProductPrice", body, UpdatePriceToolName, _ => products.Count, cancellationToken);
    }

    /// <summary>
    /// Stokları POST /updateProductStock ile günceller; Modanisa işlemi kuyruğa alıp batchId döner.
    /// </summary>
    public Task<MarketplaceToolResult> UpdateStockAsync(Guid companyId, ModanisaUpdateStockRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var items = request.Items ?? [];
        var validationError = ValidateStockItems(items);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, UpdateStockToolName, validationError));

        var products = items.Select(item =>
        {
            var product = CreateProductIdentifier(item.VariantId, item.Barcode);
            product["quantity"] = item.Quantity!.Value;
            return product;
        }).ToList();

        var body = new Dictionary<string, object> { ["Products"] = products };
        return ExecuteWithLogContextAsync(companyId, HttpMethod.Post, "updateProductStock", body, UpdateStockToolName, _ => products.Count, cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════
    // HTTP çalıştırma
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// Router zaten bağlam açtıysa onunkini korur.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteWithLogContextAsync(
        Guid companyId,
        HttpMethod method,
        string path,
        Dictionary<string, object> parameters,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        var isLocalContext = _contextAccessor.Current == null;
        if (isLocalContext)
            _contextAccessor.Set(companyId, ProviderCode, toolName);

        try
        {
            return await ExecuteApiRequestAsync(companyId, method, path, parameters, toolName, countResolver, cancellationToken);
        }
        finally
        {
            if (isLocalContext)
                _contextAccessor.Clear();
        }
    }

    /// <summary>
    /// Tüm Modanisa HTTP isteklerini ve yanıt sarmalamasını üstlenen tek merkezi metot.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteApiRequestAsync(
        Guid companyId,
        HttpMethod method,
        string path,
        Dictionary<string, object> parameters,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var username = credentials.Require("username");
            var password = credentials.Require("password");
            var baseUrl = ResolveBaseUrl(credentials.Get("base_url"));

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
            // Modanisa entegratörü User-Agent'tan tanır: "kullanıcı adı - entegratör firma" ya da "- SelfIntegration".
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BuildUserAgent(username, credentials.Get("integrator_name")));

            // Dokümanda GET parametreleri hem tabloda sorgu parametresi hem de örnekte JSON gövde olarak verildiğinden
            // GET istekleri ikisini birlikte taşır.
            var url = method == HttpMethod.Get ? $"{baseUrl}/{path}?{BuildQueryString(parameters)}" : $"{baseUrl}/{path}";
            using var httpRequest = new HttpRequestMessage(method, url)
            {
                Content = new StringContent(JsonSerializer.Serialize(parameters), Encoding.UTF8, "application/json")
            };

            using var response = await client.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Modanisa API hata: {(int)response.StatusCode} - {content}");

            // Modanisa bazı hataları 200 + "success": false ile döner.
            if (TryReadFailureMessage(content, out var failureMessage))
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Modanisa API hata: {failureMessage}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, countResolver(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Modanisa isteği başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private static string ResolveBaseUrl(string? configuredBaseUrl)
        => (string.IsNullOrWhiteSpace(configuredBaseUrl) ? DefaultBaseUrl : configuredBaseUrl.Trim()).TrimEnd('/');

    private static string BuildUserAgent(string username, string? integratorName)
        => $"{username} - {(string.IsNullOrWhiteSpace(integratorName) ? SelfIntegrationName : integratorName.Trim())}";

    private static string BuildQueryString(Dictionary<string, object> parameters)
        => string.Join("&", parameters.Select(p => $"{p.Key}={Uri.EscapeDataString(FormatQueryValue(p.Value))}"));

    private static string FormatQueryValue(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    // ══════════════════════════════════════════════════════════════
    // Doğrulama
    // ══════════════════════════════════════════════════════════════

    private static (DateTime Start, DateTime End) ResolveOrderDateRange(DateTime? start, DateTime? end)
    {
        if (start.HasValue && end.HasValue)
            return (start.Value, end.Value);

        if (start.HasValue)
            return (start.Value, Min(start.Value + MaxOrderDateRange, NowInTurkey()));

        var resolvedEnd = end ?? NowInTurkey();
        return (resolvedEnd - MaxOrderDateRange, resolvedEnd);
    }

    private static string? ValidateOrderQuery(ModanisaOrderQuery query, DateTime startDate, DateTime endDate)
    {
        if (startDate > endDate)
            return "startDateTime, endDateTime değerinden büyük olamaz.";

        if (endDate - startDate > MaxOrderDateRange)
            return "Tarih aralığı en fazla 7 gün olabilir.";

        return ValidatePaging(query.Page, query.Size)
            ?? ValidateAllowed(query.PaymentStatus, "paymentStatus", PaymentStatuses)
            ?? ValidateAllowed(query.DateType, "dateType", OrderDateTypes)
            ?? ValidateAllowed(query.Sort, "sort", SortDirections);
    }

    private static string? ValidateProductQuery(ModanisaProductQuery query)
    {
        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
            return "startDate, endDate değerinden büyük olamaz.";

        return ValidatePaging(query.Page, query.Size)
            ?? ValidateAllowed(query.ProductType, "productType", ProductTypes);
    }

    private static string? ValidatePriceItems(List<ModanisaPriceUpdateItem> items)
    {
        if (items.Count == 0)
            return "items en az bir kalem içermelidir.";

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var error = ValidateProductIdentifier(item.VariantId, item.Barcode, index);
            if (error is not null)
                return error;

            if (item.Price is not > 0m)
                return $"items[{index}].price zorunludur ve 0'dan büyük olmalıdır.";

            if (item.OldPrice.HasValue && item.OldPrice <= item.Price)
                return $"items[{index}].oldPrice, price değerinden büyük olmalıdır.";
        }

        return null;
    }

    private static string? ValidateStockItems(List<ModanisaStockUpdateItem> items)
    {
        if (items.Count == 0)
            return "items en az bir kalem içermelidir.";

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var error = ValidateProductIdentifier(item.VariantId, item.Barcode, index);
            if (error is not null)
                return error;

            if (item.Quantity is not >= 0)
                return $"items[{index}].quantity zorunludur ve 0 veya daha büyük olmalıdır.";
        }

        return null;
    }

    private static string? ValidateProductIdentifier(string? variantId, string? barcode, int index)
        => string.IsNullOrWhiteSpace(variantId) && string.IsNullOrWhiteSpace(barcode)
            ? $"items[{index}] için variantId veya barcode zorunludur."
            : null;

    private static string? ValidatePaging(int page, int size)
    {
        if (page < 1)
            return "page 1 veya daha büyük olmalıdır.";

        return size < 1 ? "size 1 veya daha büyük olmalıdır." : null;
    }

    private static string? ValidateAllowed(string? value, string fieldName, string[] allowedValues)
    {
        if (string.IsNullOrWhiteSpace(value) || allowedValues.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase))
            return null;

        return $"{fieldName} geçersiz. Geçerli değerler: {string.Join(", ", allowedValues)}.";
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    // Modanisa kalemde variant_id veya barcode'dan yalnızca birini bekler; ikisi de gelirse varyant kodu esas alınır.
    private static Dictionary<string, object> CreateProductIdentifier(string? variantId, string? barcode)
        => string.IsNullOrWhiteSpace(variantId)
            ? new Dictionary<string, object> { ["barcode"] = barcode!.Trim() }
            : new Dictionary<string, object> { ["variant_id"] = variantId.Trim() };

    private static void AddIfPresent(Dictionary<string, object> parameters, string key, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
            return;

        parameters[key] = value;
    }

    private static string FormatDate(DateTime value) => value.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    private static DateTime NowInTurkey() => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, TurkeyTimeZoneId);

    private static DateTime Min(DateTime first, DateTime second) => first < second ? first : second;

    private static bool TryReadFailureMessage(string content, out string message)
    {
        message = string.Empty;
        using var document = TryParse(content);
        if (document is null
            || document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("success", out var success)
            || success.ValueKind != JsonValueKind.False)
            return false;

        message = document.RootElement.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String
            ? messageElement.GetString() ?? content
            : content;
        return true;
    }

    private static int? TryResolveOrderCount(string json)
        => TryResolveArrayLength(json, "data", "orders", "details");

    private static int? TryResolveProductCount(string json)
        => TryResolveArrayLength(json, "data", "products");

    private static int? TryResolveArrayLength(string json, params string[] path)
    {
        using var document = TryParse(json);
        if (document is null)
            return null;

        var element = document.RootElement;
        foreach (var segment in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element))
                return null;
        }

        return element.ValueKind == JsonValueKind.Array ? element.GetArrayLength() : null;
    }

    private static JsonDocument? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
