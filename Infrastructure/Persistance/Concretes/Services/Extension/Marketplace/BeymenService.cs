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
/// Beymen için temel select (okuma) operasyonları.
/// </summary>
public class BeymenService : IBeymenService
{
    private const string ProviderCode = MarketplaceProviders.Beymen;
    private const string ToolName = "beymen_get_orders";
    private const string DefaultBaseUrl = "https://partner-api.beymen.com/";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<BeymenService> _logger;

    public BeymenService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<BeymenService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Beymen siparişlerini API üzerinden getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BeymenOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var clientId = credentials.Require(MarketplaceSettingKeys.ApiKey);
            var clientSecret = credentials.Require(MarketplaceSettingKeys.ApiSecret);
            var baseUrl = credentials.Get(MarketplaceSettingKeys.SiteUrl);

            using var client = _httpClientFactory.CreateClient();
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);

            var requestUrl = BuildOrdersUrl(baseUrl, query);
            using var response = await client.GetAsync(requestUrl, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Beymen API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveItemsCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Beymen sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private static string BuildOrdersUrl(string? configuredBaseUrl, BeymenOrderQuery query)
    {
        var baseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl) ? DefaultBaseUrl : configuredBaseUrl.Trim();
        if (!baseUrl.EndsWith("/", StringComparison.Ordinal))
            baseUrl += "/";

        var parameters = new List<string>
        {
            $"size={query.Size}",
            $"page={query.Page}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            parameters.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.ShipmentStatus))
            parameters.Add($"shipmentStatus={Uri.EscapeDataString(query.ShipmentStatus.Trim())}");

        if (query.StartDate.HasValue)
            parameters.Add($"startDate={Uri.EscapeDataString(query.StartDate.Value.ToString("yyyy-MM-dd"))}");

        if (query.EndDate.HasValue)
            parameters.Add($"endDate={Uri.EscapeDataString(query.EndDate.Value.ToString("yyyy-MM-dd"))}");

        return $"{baseUrl}orders?{string.Join("&", parameters)}";
    }

    private static int? TryResolveItemsCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (document.RootElement.TryGetProperty("items", out var itemsElement) &&
                itemsElement.ValueKind == JsonValueKind.Array)
            {
                return itemsElement.GetArrayLength();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
