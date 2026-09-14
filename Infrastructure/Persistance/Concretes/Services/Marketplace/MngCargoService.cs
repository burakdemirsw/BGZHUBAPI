using System;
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
/// MNG Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class MngCargoService : IMngCargoService
{
    private const string ProviderCode = MarketplaceProviders.MngCargo;
    private const string ToolName = "mng_get_package_status";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<MngCargoService> _logger;

    public MngCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<MngCargoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// MNG gönderi durumunu shipmentId ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetPackageStatusAsync(Guid companyId, MngPackageStatusQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ShipmentId))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "shipmentId zorunludur.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require(MarketplaceSettingKeys.ApiKey);
            var apiSecret = credentials.Require(MarketplaceSettingKeys.ApiSecret);
            var customerNumber = credentials.Require(MarketplaceSettingKeys.CustomerNumber);
            var password = credentials.Require(MarketplaceSettingKeys.Password);

            var token = await CreateTokenAsync(apiKey, apiSecret, customerNumber, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, "MNG token alınamadı.");

            using var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Add("X-IBM-Client-Id", apiKey.Trim());
            client.DefaultRequestHeaders.Add("X-IBM-Client-Secret", apiSecret);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var requestUrl = $"https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatus/{Uri.EscapeDataString(query.ShipmentId.Trim())}";
            using var response = await client.GetAsync(requestUrl, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"MNG API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveArrayCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MNG paket durum sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private async Task<string?> CreateTokenAsync(string apiKey, string apiSecret, string customerNumber, string password, CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-IBM-Client-Id", apiKey.Trim());
        client.DefaultRequestHeaders.Add("X-IBM-Client-Secret", apiSecret);

        var payload = JsonSerializer.Serialize(new
        {
            CustomerNumber = customerNumber,
            Password = password,
            IdentityType = 1
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.mngkargo.com.tr/mngapi/api/token")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("jwt", out var jwtElement) &&
                jwtElement.ValueKind == JsonValueKind.String)
            {
                return jwtElement.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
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
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
