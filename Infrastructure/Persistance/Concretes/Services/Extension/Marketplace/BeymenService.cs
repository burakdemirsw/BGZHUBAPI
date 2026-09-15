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
    private const string ProviderCode = "beymen";
    private const string ToolName = "beymen_get_orders";
    private const string DefaultBaseUrl = "https://partner-api.beymen.com/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<BeymenService> _logger;
    private readonly IExtensionRequestLogContextAccessor _contextAccessor;

    public BeymenService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<BeymenService> logger,
        IExtensionRequestLogContextAccessor contextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
        _contextAccessor = contextAccessor;
    }

    /// <summary>
    /// Beymen siparişlerini API üzerinden getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BeymenOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var isLocalContext = false;
        if (_contextAccessor.Current == null)
        {
            _contextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var clientId = credentials.Require("api_key");
            var clientSecret = credentials.Require("api_secret");
            var baseUrl = credentials.Get("siteurl");

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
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
        finally
        {
            if (isLocalContext)
            {
                _contextAccessor.Clear();
            }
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
            var response = JsonSerializer.Deserialize<BeymenOrderResponse>(json, JsonOptions);
            return response?.Items.Count;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
