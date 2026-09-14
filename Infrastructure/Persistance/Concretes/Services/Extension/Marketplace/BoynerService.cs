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
/// Boyner için temel select (okuma) operasyonları.
/// </summary>
public class BoynerService : IBoynerService
{
    private const string ProviderCode = MarketplaceProviders.Boyner;
    private const string ToolName = "boyner_get_orders";
    private const string DefaultBaseUrl = "https://merchantapi.boyner.com.tr/sapigw";
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<BoynerService> _logger;

    public BoynerService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<BoynerService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Boyner siparişlerini filtre parametreleriyle getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, BoynerOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.StartDate.HasValue && query.EndDate.HasValue && query.StartDate.Value > query.EndDate.Value)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "startDate, endDate değerinden büyük olamaz.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var sellerId = credentials.Require(MarketplaceSettingKeys.SellerId);
            var clientId = credentials.Get(MarketplaceSettingKeys.ClientId) ?? credentials.Get(MarketplaceSettingKeys.ApiKey);
            var clientSecret = credentials.Get(MarketplaceSettingKeys.ClientSecret) ?? credentials.Get(MarketplaceSettingKeys.ApiSecret);

            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, "client_id/client_secret veya api_key/api_secret ayarları zorunludur.");

            var baseUrl = credentials.Get(MarketplaceSettingKeys.BaseUrl) ?? credentials.Get(MarketplaceSettingKeys.SiteUrl) ?? DefaultBaseUrl;
            var userAgent = credentials.Get(MarketplaceSettingKeys.UserAgent) ?? $"{sellerId} - SelfIntegration";

            using var client = _httpClientFactory.CreateClient();
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

            var endpoint = BuildOrdersEndpoint(baseUrl, sellerId, query);
            using var response = await client.GetAsync(endpoint, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Boyner API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveArrayCount(content, "content"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Boyner sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private static string BuildOrdersEndpoint(string baseUrl, string sellerId, BoynerOrderQuery query)
    {
        var normalizedBaseUrl = NormalizeBaseUrl(baseUrl);
        var page = query.Page < 0 ? 0 : query.Page;
        var size = query.Size <= 0 ? 50 : query.Size;

        var parts = new List<string>
        {
            $"page={page}",
            $"size={size}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber.Trim())}");

        if (!string.IsNullOrWhiteSpace(query.Status))
            parts.Add($"shipmentPackageStatus={Uri.EscapeDataString(query.Status.Trim())}");

        if (query.StartDate.HasValue)
            parts.Add($"startDate={ToUnixTimeMilliseconds(query.StartDate.Value)}");

        if (query.EndDate.HasValue)
            parts.Add($"endDate={ToUnixTimeMilliseconds(query.EndDate.Value)}");

        return $"{normalizedBaseUrl}/suppliers/{Uri.EscapeDataString(sellerId)}/orders?{string.Join("&", parts)}";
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

    private static long ToUnixTimeMilliseconds(DateTime dateTime)
        => new DateTimeOffset(dateTime, TurkeyOffset).ToUnixTimeMilliseconds();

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
