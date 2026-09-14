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
public class TrendyolSelectService : ITrendyolSelectService
{
    private const string ProviderCode = MarketplaceProviders.Trendyol;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<TrendyolSelectService> _logger;

    public TrendyolSelectService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<TrendyolSelectService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TrendyolOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require(MarketplaceSettingKeys.ApiKey);
            var apiSecret = credentials.Require(MarketplaceSettingKeys.ApiSecret);
            var sellerId = credentials.Require(MarketplaceSettingKeys.SellerId);

            using var client = _httpClientFactory.CreateClient();
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"{sellerId}-SelfIntegration");

            var queryString = BuildQueryString(query);
            var url = $"https://apigw.trendyol.com/integration/order/sellers/{Uri.EscapeDataString(sellerId)}/orders{queryString}";

            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, "trendyol_get_orders", $"Trendyol API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, "trendyol_get_orders", content, TryResolveArrayCount(content, "content"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Trendyol sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, "trendyol_get_orders", ex.Message);
        }
    }

    private static string BuildQueryString(TrendyolOrderQuery query)
    {
        var parts = new List<string>
        {
            $"page={query.Page}",
            $"size={query.Size}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber)}");

        if (!string.IsNullOrWhiteSpace(query.Status))
            parts.Add($"status={Uri.EscapeDataString(query.Status)}");

        if (query.StartDate.HasValue)
            parts.Add($"startDate={Uri.EscapeDataString(query.StartDate.Value.ToUniversalTime().ToString("O"))}");

        if (query.EndDate.HasValue)
            parts.Add($"endDate={Uri.EscapeDataString(query.EndDate.Value.ToUniversalTime().ToString("O"))}");

        return $"?{string.Join("&", parts)}";
    }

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
}
