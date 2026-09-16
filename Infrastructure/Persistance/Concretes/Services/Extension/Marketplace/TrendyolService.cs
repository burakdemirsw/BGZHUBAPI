using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Trendyol için temel select (okuma) operasyonları.
/// </summary>
public class TrendyolService(
    IHttpClientFactory httpClientFactory,
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionRequestLogContextAccessor contextAccessor,
    ILogger<TrendyolService> logger) : ITrendyolService
{
    private const string ProviderCode = "trendyol";
    private const string OrderModule = "order";
    private const string ProductModule = "product";
    private const string ProductsInventoryToolName = "trendyol_get_products_inventory";
    private const string ProductBaseToolName = "trendyol_get_product_by_barcode";
    private const int MaxInventoryPageSize = 100;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (toolName, path, validationError) = ResolveRequestParameters(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, toolName, validationError));

        return ExecuteWithLogContextAsync(companyId, OrderModule, path, toolName, TryResolveOrderCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(StartDate: startDate, EndDate: endDate, Page: page, Size: size, Status: status), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(OrderNumber: orderNumber), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(PackageNumber: packageNumber), cancellationToken);

    public Task<MarketplaceToolResult> GetProductsInventoryAndPriceAsync(Guid companyId, TrendyolProductInventoryQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var validationError = ValidateInventoryQuery(query);
        if (validationError is not null)
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ProductsInventoryToolName, validationError));

        return ExecuteWithLogContextAsync(companyId, ProductModule, BuildInventoryPath(query), ProductsInventoryToolName, TryResolveInventoryCount, cancellationToken);
    }

    public Task<MarketplaceToolResult> GetProductBaseByBarcodeAsync(Guid companyId, string barcode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            return Task.FromResult(MarketplaceToolResult.Fail(ProviderCode, ProductBaseToolName, "barcode zorunludur."));

        var path = $"/product/{Uri.EscapeDataString(barcode.Trim())}";
        return ExecuteWithLogContextAsync(companyId, ProductModule, path, ProductBaseToolName, _ => 1, cancellationToken);
    }

    /// <summary>
    /// Router dışından (ör. controller) gelen çağrılarda da istek loglarının doğru tool adıyla yazılmasını sağlar.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteWithLogContextAsync(
        Guid companyId,
        string apiModule,
        string requestPath,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await ExecuteApiRequestAsync(companyId, apiModule, requestPath, toolName, countResolver, cancellationToken);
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
    /// Tüm HTTP isteklerini ve yanıt basımını üstlenen tek merkezi metot.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteApiRequestAsync(
        Guid companyId,
        string apiModule,
        string requestPath,
        string toolName,
        Func<string, int?> countResolver,
        CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var sellerId = credentials.Require("seller_id");

            using var client = httpClientFactory.CreateClient("extension-http-logger");
            var authHeader = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authHeader);
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"{sellerId}-SelfIntegration");

            var url = $"https://apigw.trendyol.com/integration/{apiModule}/sellers/{Uri.EscapeDataString(sellerId)}{requestPath}";
            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Trendyol API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, countResolver(content));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Trendyol select başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private static (string ToolName, string Path, string? ValidationError) ResolveRequestParameters(TrendyolOrderQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.PackageNumber))
        {
            return ("trendyol_get_order_by_package_number",
                    $"/shipment-packages?packageNumber={Uri.EscapeDataString(query.PackageNumber.Trim())}",
                    null);
        }

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
        {
            return ("trendyol_get_order_by_order_number",
                    BuildOrdersPath(0, 50, query.OrderNumber.Trim(), null, null, null),
                    null);
        }

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate > query.EndDate)
        {
            return ("trendyol_get_orders_by_date", string.Empty, "StartDate, EndDate değerinden büyük olamaz.");
        }

        var isDateSearch = query.StartDate.HasValue || query.EndDate.HasValue;
        var toolName = isDateSearch ? "trendyol_get_orders_by_date" : "trendyol_get_orders";

        var startDate = query.StartDate ?? (isDateSearch ? DateTime.UtcNow.AddDays(-1) : null);
        var endDate = query.EndDate ?? (isDateSearch ? DateTime.UtcNow : null);

        return (toolName, BuildOrdersPath(query.Page, query.Size, null, query.Status, startDate, endDate), null);
    }

    private static string BuildOrdersPath(int page, int size, string? orderNumber, string? status, DateTime? startDate, DateTime? endDate)
    {
        var parts = new List<string> { $"page={page}", $"size={size}" };

        if (!string.IsNullOrWhiteSpace(orderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(orderNumber)}");

        if (!string.IsNullOrWhiteSpace(status))
            parts.Add($"status={Uri.EscapeDataString(status)}");

        if (startDate.HasValue)
            parts.Add($"startDate={ToUnixTimeMilliseconds(startDate.Value)}");

        if (endDate.HasValue)
            parts.Add($"endDate={ToUnixTimeMilliseconds(endDate.Value)}");

        return $"/orders?{string.Join("&", parts)}";
    }

    private static long ToUnixTimeMilliseconds(DateTime dateTime)
        => new DateTimeOffset(dateTime.ToUniversalTime()).ToUnixTimeMilliseconds();

    private static string? ValidateInventoryQuery(TrendyolProductInventoryQuery query)
    {
        // Filtresiz sorgu tüm kataloğu sayfalayarak döner; stok sorgusu her zaman belirli bir ürüne yöneliktir.
        if (string.IsNullOrWhiteSpace(query.Barcode) && string.IsNullOrWhiteSpace(query.ProductCode))
            return "barcode veya productCode zorunludur.";

        if (query.Page < 0)
            return "page 0'dan küçük olamaz.";

        if (query.Size is < 1 or > MaxInventoryPageSize)
            return $"size 1 ile {MaxInventoryPageSize} arasında olmalıdır.";

        return null;
    }

    private static string BuildInventoryPath(TrendyolProductInventoryQuery query)
    {
        var parts = new List<string> { $"page={query.Page}", $"size={query.Size}" };

        AddIfNotEmpty(parts, "barcode", query.Barcode);
        AddIfNotEmpty(parts, "productMainId", query.ProductCode);

        return $"/products/approved/inventory-and-price?{string.Join("&", parts)}";
    }

    private static void AddIfNotEmpty(List<string> parts, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            parts.Add($"{key}={Uri.EscapeDataString(value.Trim())}");
    }

    private static int? TryResolveOrderCount(string json)
        => TryDeserialize<TrendyolOrderResponse>(json)?.Content?.Count;

    private static int? TryResolveInventoryCount(string json)
        => TryDeserialize<TrendyolProductInventoryResponse>(json)?.Content?.Count;

    private static T? TryDeserialize<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }
}