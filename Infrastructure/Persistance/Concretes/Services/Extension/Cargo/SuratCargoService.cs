using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Sürat Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class SuratCargoService : ISuratCargoService
{
    private const string ProviderCode = MarketplaceProviders.SuratCargo;
    private const string ToolName = "surat_get_tracking";
    private const string BaseUrl = "https://api01.suratkargo.com.tr/api/KargoTakipHareketDetayi";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<SuratCargoService> _logger;

    public SuratCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<SuratCargoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, SuratTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ReferenceId))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "referenceId zorunludur.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny(
                MarketplaceSettingKeys.ApiKeyGo,
                MarketplaceSettingKeys.ApiKeyAo,
                MarketplaceSettingKeys.UserName,
                MarketplaceSettingKeys.LegacyUserName);
            var password = credentials.RequireAny(
                MarketplaceSettingKeys.PasswordGo,
                MarketplaceSettingKeys.PasswordAo,
                MarketplaceSettingKeys.ApiSecretGo,
                MarketplaceSettingKeys.ApiSecretAo,
                MarketplaceSettingKeys.Password);

            var requestUrl = $"{BaseUrl}?CariKodu={Uri.EscapeDataString(userName)}&Sifre={Uri.EscapeDataString(password)}&WebSiparisKodu={Uri.EscapeDataString(query.ReferenceId.Trim())}";

            using var client = _httpClientFactory.CreateClient();
            using var response = await client.GetAsync(requestUrl, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Sürat API hata: {(int)response.StatusCode} - {content}");

            return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, TryResolveShipmentCount(content));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sürat takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private static int? TryResolveShipmentCount(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("Gonderiler", out var shipmentsElement) || shipmentsElement.ValueKind != JsonValueKind.Array)
                return null;

            return shipmentsElement.GetArrayLength();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
