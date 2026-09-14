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
/// Hepsijet için GET odaklı okuma operasyonları.
/// </summary>
public class HepsijetCargoService : IHepsijetCargoService
{
    private const string ProviderCode = MarketplaceProviders.HepsijetCargo;
    private const string ToolName = "hepsijet_get_tracking";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<HepsijetCargoService> _logger;

    public HepsijetCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<HepsijetCargoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Hepsijet takip bilgisini barkod ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, HepsijetTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.Barcode))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "barcode zorunludur.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny(MarketplaceSettingKeys.UserName, MarketplaceSettingKeys.LegacyUserName);
            var password = credentials.Require(MarketplaceSettingKeys.Password);

            var token = await GetTokenAsync(userName, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, "Hepsijet token alınamadı.");

            using var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Add("X-Auth-Token", token);

            var payload = JsonSerializer.Serialize(new
            {
                Barcodes = new List<string> { query.Barcode.Trim() },
                IsTrackAdded = true
            });

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://integration.hepsijet.com/delivery/integration/track")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Hepsijet API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveTrackingCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsijet takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private async Task<string?> GetTokenAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var authToken = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));

        using var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authToken);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.GetAsync("https://integration.hepsijet.com/auth/getToken", cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!dataElement.TryGetProperty("token", out var tokenElement) || tokenElement.ValueKind != JsonValueKind.String)
                return null;

            return tokenElement.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? TryResolveTrackingCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.Array)
                return null;

            return dataElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
