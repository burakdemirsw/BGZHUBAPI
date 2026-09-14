using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;
using TicimaxOrderService;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Ticimax için temel select (okuma) operasyonları.
/// </summary>
public class TicimaxService : ITicimaxService
{
    private const string ProviderCode = "ticimax";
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
            includeDetails: false,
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
            includeDetails: true,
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
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = _httpClientFactory.CreateClient("extension-http-logger");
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
        bool includeDetails,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var siteUrl = credentials.Require("siteurl");
            var webServiceCode = credentials.Require("web_service_code");

            using var client = CreateClient(siteUrl);
            var filtre = BuildSelectOrderFilter(query, includeDetails);
            var sayfalama = BuildSelectOrderPaging(query);

            var siparisler = await client.SelectSiparisAsync(webServiceCode, filtre, sayfalama);
            var dataJson = JsonSerializer.Serialize(siparisler ?? new List<WebSiparis>());

            return MarketplaceToolResult.Ok(ProviderCode, operationName, dataJson, siparisler?.Count ?? 0);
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

    private static WebSiparisFiltre BuildSelectOrderFilter(TicimaxOrderQuery query, bool includeDetails)
    {
        return new WebSiparisFiltre
        {
            SiparisTarihiBas = query.StartDate,
            SiparisTarihiSon = query.EndDate,
            EntegrasyonAktarildi = -1,
            EntegrasyonParams = new WebSiparisEntegrasyon
            {
                AlanDeger = string.Empty,
                Deger = string.Empty,
                EntegrasyonKodu = string.Empty,
                EntegrasyonParamsAktif = true,
                TabloAlan = string.Empty,
                Tanim = string.Empty
            },
            IptalEdilmisUrunler = true,
            FaturaNo = string.Empty,
            OdemeDurumu = -1,
            OdemeTipi = -1,
            SiparisDurumu = -1,
            SiparisID = query.OrderId is > 0 ? query.OrderId.Value : -1,
            SiparisKaynagi = string.Empty,
            SiparisKodu = string.Empty,
            TedarikciID = -1,
            UyeID = -1,
            SiparisNo = query.OrderNumber ?? string.Empty,
            UyeTelefon = string.Empty,
            UrunGetir = includeDetails,
            OdemeGetir = includeDetails
        };
    }

    private static WebSiparisSayfalama BuildSelectOrderPaging(TicimaxOrderQuery query)
    {
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 25 : query.PageSize;

        return new WebSiparisSayfalama
        {
            BaslangicIndex = (page - 1) * pageSize,
            KayitSayisi = pageSize,
            SiralamaDegeri = "id",
            SiralamaYonu = "Desc"
        };
    }

    private static SiparisServisClient CreateClient(string siteUrl)
    {
        var endpoint = BuildEndpoint(siteUrl, "SiparisServis.svc");
        var binding = new BasicHttpBinding(BasicHttpSecurityMode.Transport)
        {
            Security =
            {
                Transport = new HttpTransportSecurity
                {
                    ClientCredentialType = HttpClientCredentialType.None
                }
            },
            MaxReceivedMessageSize = 104857600,
            OpenTimeout = TimeSpan.FromMinutes(2),
            CloseTimeout = TimeSpan.FromMinutes(2),
            SendTimeout = TimeSpan.FromMinutes(2),
            ReceiveTimeout = TimeSpan.FromMinutes(2)
        };

        return new SiparisServisClient(binding, new EndpointAddress(endpoint));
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
