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
/// Hepsiburada için temel select (okuma) operasyonları.
/// </summary>
public class HepsiburadaService : IHepsiburadaService
{
    private const string ProviderCode = "hepsiburada";
    private const string HepsiburadaGetOrdersTool = "hepsiburada_get_orders";
    private const string HepsiburadaGetOrdersByDateTool = "hepsiburada_get_orders_by_date";
    private const string HepsiburadaGetOrderByOrderNumberTool = "hepsiburada_get_order_by_order_number";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<HepsiburadaService> _logger;

    public HepsiburadaService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<HepsiburadaService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            return await GetOrderByOrderNumberAsync(companyId, query.OrderNumber, cancellationToken);

        if (query.StartDate.HasValue || query.EndDate.HasValue)
        {
            var startDate = query.StartDate ?? DateTime.UtcNow.AddDays(-1);
            var endDate = query.EndDate ?? DateTime.UtcNow;
            return await GetOrdersByDateRangeAsync(companyId, startDate, endDate, query.Offset, query.Limit, cancellationToken);
        }

        return await GetOrdersCoreAsync(
            companyId,
            BuildQueryString(query.Offset, query.Limit, null, null, null),
            HepsiburadaGetOrdersTool,
            cancellationToken);
    }

    /// <summary>
    /// Hepsiburada siparişlerini tarih aralığına göre çeker.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersByDateRangeAsync(Guid companyId, DateTime startDate, DateTime endDate, int offset = 0, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
            return MarketplaceToolResult.Fail(ProviderCode, HepsiburadaGetOrdersByDateTool, "StartDate, EndDate değerinden büyük olamaz.");

        return await GetOrdersCoreAsync(
            companyId,
            BuildQueryString(offset, limit, null, startDate, endDate),
            HepsiburadaGetOrdersByDateTool,
            cancellationToken);
    }

    /// <summary>
    /// Hepsiburada'da sipariş numarasına göre sipariş çeker.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrderByOrderNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            return MarketplaceToolResult.Fail(ProviderCode, HepsiburadaGetOrderByOrderNumberTool, "orderNumber zorunludur.");

        return await GetOrdersCoreAsync(
            companyId,
            BuildQueryString(0, 50, orderNumber.Trim(), null, null),
            HepsiburadaGetOrderByOrderNumberTool,
            cancellationToken);
    }

    private async Task<MarketplaceToolResult> GetOrdersCoreAsync(Guid companyId, string queryString, string toolName, CancellationToken cancellationToken)
    {
        try
        {
            var (content, statusCode, isSuccess) = await ExecuteApiRequestAsync(companyId, queryString, cancellationToken);

            if (!isSuccess)
                return MarketplaceToolResult.Fail(ProviderCode, toolName, $"Hepsiburada API hata: {statusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, toolName, content, TryResolveArrayCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsiburada sipariş select başarısız. CompanyId={CompanyId}, ToolName={ToolName}", companyId, toolName);
            return MarketplaceToolResult.Fail(ProviderCode, toolName, ex.Message);
        }
    }

    private async Task<(string Content, int StatusCode, bool IsSuccess)> ExecuteApiRequestAsync(Guid companyId, string queryString, CancellationToken cancellationToken)
    {
        var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var sellerId = credentials.Require("seller_id");
        var apiKey = credentials.Require("api_key");
        var userAgent = credentials.Require("user_agent");

        using var client = _httpClientFactory.CreateClient("extension-http-logger");
        var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sellerId}:{apiKey}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        var url = $"https://mpop.hepsiburada.com/order/merchantid/{Uri.EscapeDataString(sellerId)}{queryString}";
        using var response = await client.GetAsync(url, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return (content, (int)response.StatusCode, response.IsSuccessStatusCode);
    }

    private static string BuildQueryString(int offset, int limit, string? orderNumber, DateTime? startDate, DateTime? endDate)
    {
        var parts = new List<string>
        {
            $"offset={offset}",
            $"limit={limit}"
        };

        if (!string.IsNullOrWhiteSpace(orderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(orderNumber)}");

        if (startDate.HasValue)
            parts.Add($"startDate={Uri.EscapeDataString(startDate.Value.ToUniversalTime().ToString("O"))}");

        if (endDate.HasValue)
            parts.Add($"endDate={Uri.EscapeDataString(endDate.Value.ToUniversalTime().ToString("O"))}");

        return $"?{string.Join("&", parts)}";
    }

    private static int? TryResolveArrayCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
                return document.RootElement.GetArrayLength();

            var response = JsonSerializer.Deserialize<HepsiburadaOrderListResponse>(json, JsonOptions);
            return response?.Items.Count;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

