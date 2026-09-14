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
public class TrendyolService : ITrendyolService
{
    private const string ProviderCode = MarketplaceProviders.Trendyol;
    private const string TrendyolGetOrdersTool = "trendyol_get_orders";
    private const string TrendyolGetOrdersByDateTool = "trendyol_get_orders_by_date";
    private const string TrendyolGetOrderByOrderNumberTool = "trendyol_get_order_by_order_number";
    private const string TrendyolGetOrderByPackageNumberTool = "trendyol_get_order_by_package_number";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<TrendyolService> _logger;

    public TrendyolService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<TrendyolService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!string.IsNullOrWhiteSpace(query.PackageNumber))
            return await GetOrderByPackageNumberAsync(companyId, query.PackageNumber, cancellationToken);

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            return await GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);

        if (query.StartDate.HasValue || query.EndDate.HasValue)
        {
            var startDate = query.StartDate ?? DateTime.UtcNow.AddDays(-1);
            var endDate = query.EndDate ?? DateTime.UtcNow;
            return await GetOrdersByDateRangeAsync(companyId, startDate, endDate, query.Page, query.Size, query.Status, cancellationToken);
        }

        return await GetOrdersCoreAsync(
            companyId,
            BuildOrdersPath(query.Page, query.Size, query.OrderNumber, query.Status, query.StartDate, query.EndDate),
            TrendyolGetOrdersTool,
            cancellationToken);
    }

    /// <summary>
    /// Trendyol siparişlerini tarih aralığına göre çeker.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int page = 0, int size = 50, string? status = null, CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
            return MarketplaceToolResult.Fail(ProviderCode, TrendyolGetOrdersByDateTool, "StartDate, EndDate değerinden büyük olamaz.");

        return await GetOrdersCoreAsync(
            companyId,
            BuildOrdersPath(page, size, null, status, startDate, endDate),
            TrendyolGetOrdersByDateTool,
            cancellationToken);
    }

    /// <summary>
    /// Trendyol'da sipariş numarasına göre sipariş çeker.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            return MarketplaceToolResult.Fail(ProviderCode, TrendyolGetOrderByOrderNumberTool, "orderNumber zorunludur.");

        return await GetOrdersCoreAsync(
            companyId,
            BuildOrdersPath(0, 50, orderNumber.Trim(), null, null, null),
            TrendyolGetOrderByOrderNumberTool,
            cancellationToken);
    }

    /// <summary>
    /// Trendyol'da paket numarasına göre sipariş/paket çeker.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrderByPackageNumberAsync(Guid companyId, string packageNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageNumber))
            return MarketplaceToolResult.Fail(ProviderCode, TrendyolGetOrderByPackageNumberTool, "packageNumber zorunludur.");

        var path = $"/shipment-packages?packageNumber={Uri.EscapeDataString(packageNumber.Trim())}";
        return await GetOrdersCoreAsync(companyId, path, TrendyolGetOrderByPackageNumberTool, cancellationToken);
    }

    private async Task<MarketplaceToolResult> GetOrdersCoreAsync(Guid companyId, string requestPath, string toolName, CancellationToken cancellationToken)
    {
        try
        {
            var trendyolClientInfo = await GetTrendyolClientAsync(companyId, cancellationToken);
            using var client = trendyolClientInfo.Client;

            var url = $"https://apigw.trendyol.com/integration/order/sellers/{Uri.EscapeDataString(trendyolClientInfo.SellerId)}{requestPath}";
            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Trendyol API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, TryResolveArrayCount(content, "content"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Trendyol sipariş select başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private async Task<TrendyolClientInfo> GetTrendyolClientAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var apiKey = credentials.Require(MarketplaceSettingKeys.ApiKey);
        var apiSecret = credentials.Require(MarketplaceSettingKeys.ApiSecret);
        var sellerId = credentials.Require(MarketplaceSettingKeys.SellerId);

        var client = _httpClientFactory.CreateClient();
        var authorizationHeader = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authorizationHeader);
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"{sellerId}-SelfIntegration");

        return new TrendyolClientInfo(client, sellerId);
    }

    private static string BuildOrdersPath(int page, int size, string? orderNumber, string? status, DateTime? startDate, DateTime? endDate)
    {
        var parts = new List<string>
        {
            $"page={page}",
            $"size={size}"
        };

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

    private static int? TryResolveArrayCount(string json, string arrayPropertyName)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty(arrayPropertyName, out var arrayElement) &&
                arrayElement.ValueKind == JsonValueKind.Array)
                return arrayElement.GetArrayLength();

            if (document.RootElement.ValueKind == JsonValueKind.Array)
                return document.RootElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private readonly record struct TrendyolClientInfo(HttpClient Client, string SellerId);
}
