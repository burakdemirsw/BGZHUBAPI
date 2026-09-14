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
public class HepsiburadaSelectService : IHepsiburadaSelectService
{
    private const string ProviderCode = MarketplaceProviders.Hepsiburada;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<HepsiburadaSelectService> _logger;

    public HepsiburadaSelectService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<HepsiburadaSelectService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, HepsiburadaOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var sellerId = credentials.Require(MarketplaceSettingKeys.SellerId);
            var apiKey = credentials.Require(MarketplaceSettingKeys.ApiKey);
            var userAgent = credentials.Require(MarketplaceSettingKeys.UserAgent);

            using var client = _httpClientFactory.CreateClient();
            var authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sellerId}:{apiKey}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authValue);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

            var queryString = BuildQueryString(query);
            var url = $"https://mpop.hepsiburada.com/order/merchantid/{Uri.EscapeDataString(sellerId)}{queryString}";
            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, "hepsiburada_get_orders", $"Hepsiburada API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, "hepsiburada_get_orders", content, TryResolveArrayCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsiburada sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, "hepsiburada_get_orders", ex.Message);
        }
    }

    private static string BuildQueryString(HepsiburadaOrderQuery query)
    {
        var parts = new List<string>
        {
            $"offset={query.Offset}",
            $"limit={query.Limit}"
        };

        if (!string.IsNullOrWhiteSpace(query.OrderNumber))
            parts.Add($"orderNumber={Uri.EscapeDataString(query.OrderNumber)}");

        if (query.StartDate.HasValue)
            parts.Add($"startDate={Uri.EscapeDataString(query.StartDate.Value.ToUniversalTime().ToString("O"))}");

        if (query.EndDate.HasValue)
            parts.Add($"endDate={Uri.EscapeDataString(query.EndDate.Value.ToUniversalTime().ToString("O"))}");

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

            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("items", out var itemsElement) &&
                itemsElement.ValueKind == JsonValueKind.Array)
                return itemsElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}

