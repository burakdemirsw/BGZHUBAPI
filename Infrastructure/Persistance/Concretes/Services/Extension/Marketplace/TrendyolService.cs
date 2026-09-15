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
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (toolName, path, validationError) = ResolveRequestParameters(query);
        if (validationError is not null)
            return MarketplaceToolResult.Fail(ProviderCode, toolName, validationError);

        var isLocalContext = false;
        if (contextAccessor.Current == null)
        {
            contextAccessor.Set(companyId, ProviderCode, toolName);
            isLocalContext = true;
        }

        try
        {
            return await ExecuteApiRequestAsync(companyId, path, toolName, cancellationToken);
        }
        finally
        {
            if (isLocalContext)
            {
                contextAccessor.Clear();
            }
        }
    }

    public Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(StartDate: startDate, EndDate: endDate, Page: page, Size: size, Status: status), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(OrderNumber: orderNumber), cancellationToken);

    public Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default)
        => GetOrdersAsync(companyId, new TrendyolOrderQuery(PackageNumber: packageNumber), cancellationToken);

    /// <summary>
    /// Tüm HTTP isteklerini ve yanıt basımını üstlenen tek merkezi metot.
    /// </summary>
    private async Task<MarketplaceToolResult> ExecuteApiRequestAsync(Guid companyId, string requestPath, string toolName, CancellationToken cancellationToken)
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

            var url = $"https://apigw.trendyol.com/integration/order/sellers/{Uri.EscapeDataString(sellerId)}{requestPath}";
            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Trendyol API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, TryResolveOrderCount(content));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Trendyol sipariş select başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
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

    private static int? TryResolveOrderCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            return JsonSerializer.Deserialize<TrendyolOrderResponse>(json, JsonOptions)?.Content?.Count;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}