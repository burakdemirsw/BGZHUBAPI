using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Ticimax için temel select (okuma) operasyonları.
/// </summary>
public class TicimaxSelectService : ITicimaxSelectService
{
    private const string ProviderCode = MarketplaceProviders.Ticimax;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<TicimaxSelectService> _logger;

    public TicimaxSelectService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<TicimaxSelectService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require(MarketplaceSettingKeys.SiteUrl);
            var webServiceCode = credentials.Require(MarketplaceSettingKeys.WebServiceCode);

            using var client = _httpClientFactory.CreateClient();
            var endpoint = BuildEndpoint(siteUrl, "SiparisServis.svc");
            var soapBody = BuildSelectOrderEnvelope(webServiceCode, query);

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(soapBody, Encoding.UTF8, "text/xml")
            };

            request.Headers.TryAddWithoutValidation("SOAPAction", "http://tempuri.org/ISiparisServis/SelectSiparis");

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, "ticimax_select_orders", $"Ticimax SOAP hata: {(int)response.StatusCode} - {content}");

            var wrapped = JsonSerializer.Serialize(new { soap = content });
            return MarketplaceToolResult.Ok(ProviderCode, "ticimax_select_orders", wrapped, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, "ticimax_select_orders", ex.Message);
        }
    }

    private static string BuildEndpoint(string siteUrl, string servicePath)
    {
        var normalized = siteUrl.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            normalized = $"https://{normalized}";

        normalized = normalized.TrimEnd('/');
        return $"{normalized}/Servis/{servicePath}";
    }

    private static string BuildSelectOrderEnvelope(string webServiceCode, TicimaxOrderQuery query)
    {
        var startDate = query.StartDate?.ToString("yyyy-MM-ddTHH:mm:ss") ?? string.Empty;
        var endDate = query.EndDate?.ToString("yyyy-MM-ddTHH:mm:ss") ?? string.Empty;

        return $"""
<?xml version="1.0" encoding="utf-8"?>
<s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/">
  <s:Body>
    <SelectSiparis xmlns="http://tempuri.org/">
      <UyeKodu>{System.Security.SecurityElement.Escape(webServiceCode)}</UyeKodu>
      <f>
        <SiparisID>{query.OrderId?.ToString() ?? string.Empty}</SiparisID>
        <SiparisNo>{System.Security.SecurityElement.Escape(query.OrderNumber ?? string.Empty)}</SiparisNo>
        <BaslangicTarihi>{startDate}</BaslangicTarihi>
        <BitisTarihi>{endDate}</BitisTarihi>
      </f>
      <s>
        <SayfaNo>{query.Page}</SayfaNo>
        <SayfaKayitSayisi>{query.PageSize}</SayfaKayitSayisi>
      </s>
    </SelectSiparis>
  </s:Body>
</s:Envelope>
""";
    }
}
