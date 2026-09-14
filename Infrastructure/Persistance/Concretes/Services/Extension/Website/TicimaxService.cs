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
public class TicimaxService : ITicimaxService
{
    private const string ProviderCode = MarketplaceProviders.Ticimax;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<TicimaxService> _logger;

    public TicimaxService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<TicimaxService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    public async Task<MarketplaceToolResult> GetOrdersAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return await ExecuteSelectSiparisAsync(
            companyId,
            query,
            "ticimax_select_orders",
            cancellationToken);
    }

    public async Task<MarketplaceToolResult> GetOrderAsync(Guid companyId, TicimaxOrderQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.OrderId is null or <= 0 && string.IsNullOrWhiteSpace(query.OrderNumber))
            return MarketplaceToolResult.Fail(ProviderCode, "ticimax_get_order", "orderId veya orderNumber zorunludur.");

        var singleOrderQuery = query with { Page = 1, PageSize = 1 };

        return await ExecuteSelectSiparisAsync(
            companyId,
            singleOrderQuery,
            "ticimax_get_order",
            cancellationToken);
    }

    public async Task<MarketplaceToolResult> UpdateOrderStatusAsync(Guid companyId, TicimaxOrderStatusUpdateQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.OrderId is null or <= 0 && string.IsNullOrWhiteSpace(query.OrderNumber))
            return MarketplaceToolResult.Fail(ProviderCode, "ticimax_update_order_status", "orderId veya orderNumber zorunludur.");

        if (query.Status < 0 || query.Status > 18)
            return MarketplaceToolResult.Fail(ProviderCode, "ticimax_update_order_status", "status 0-18 aralığında olmalıdır.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require(MarketplaceSettingKeys.SiteUrl);
            var webServiceCode = credentials.Require(MarketplaceSettingKeys.WebServiceCode);

            using var client = _httpClientFactory.CreateClient();
            var endpoint = BuildEndpoint(siteUrl, "SiparisServis.svc");
            var soapBody = BuildSetOrderStatusEnvelope(webServiceCode, query);

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(soapBody, Encoding.UTF8, "text/xml")
            };

            request.Headers.TryAddWithoutValidation("SOAPAction", "http://tempuri.org/ISiparisServis/SetSiparisDurum");

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, "ticimax_update_order_status", $"Ticimax SOAP hata: {(int)response.StatusCode} - {content}");

            var wrapped = JsonSerializer.Serialize(new { soap = content });
            return MarketplaceToolResult.Ok(ProviderCode, "ticimax_update_order_status", wrapped, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ticimax sipariş durum güncelleme başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, "ticimax_update_order_status", ex.Message);
        }
    }

    private async Task<MarketplaceToolResult> ExecuteSelectSiparisAsync(
        Guid companyId,
        TicimaxOrderQuery query,
        string operationName,
        CancellationToken cancellationToken)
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
                return MarketplaceToolResult.Fail(ProviderCode, operationName, $"Ticimax SOAP hata: {(int)response.StatusCode} - {content}");

            var wrapped = JsonSerializer.Serialize(new { soap = content });
            return MarketplaceToolResult.Ok(ProviderCode, operationName, wrapped, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ticimax sipariş select başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, operationName, ex.Message);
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

    private static string BuildSetOrderStatusEnvelope(string webServiceCode, TicimaxOrderStatusUpdateQuery query)
    {
        return $"""
<?xml version="1.0" encoding="utf-8"?>
<s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/">
  <s:Body>
    <SetSiparisDurum xmlns="http://tempuri.org/">
      <UyeKodu>{System.Security.SecurityElement.Escape(webServiceCode)}</UyeKodu>
      <request>
        <Durum>{query.Status}</Durum>
        <KargoTakipLink>{System.Security.SecurityElement.Escape(query.CargoTrackingLink ?? string.Empty)}</KargoTakipLink>
        <KargoTakipNo>{System.Security.SecurityElement.Escape(query.CargoTrackingNo ?? string.Empty)}</KargoTakipNo>
        <MailBilgilendir>{(query.SendMailNotification ? "true" : "false")}</MailBilgilendir>
        <SiparisID>{query.OrderId?.ToString() ?? "0"}</SiparisID>
        <SiparisNo>{System.Security.SecurityElement.Escape(query.OrderNumber ?? string.Empty)}</SiparisNo>
      </request>
    </SetSiparisDurum>
  </s:Body>
</s:Envelope>
""";
    }
}
