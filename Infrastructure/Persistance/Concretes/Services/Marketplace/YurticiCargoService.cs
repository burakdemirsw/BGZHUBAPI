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
/// Yurtiçi Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class YurticiCargoService : IYurticiCargoService
{
    private const string ProviderCode = MarketplaceProviders.YurticiCargo;
    private const string ToolName = "yurtici_get_tracking";
    private const string DefaultWsUrl = "https://ws.yurticikargo.com/KOPSWebServices/ShippingOrderDispatcherServices";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<YurticiCargoService> _logger;

    public YurticiCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<YurticiCargoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, YurticiTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.CargoBarcode))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "cargoBarcode zorunludur.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.Require(MarketplaceSettingKeys.UserName);
            var password = credentials.Require(MarketplaceSettingKeys.Password);
            var wsUrl = credentials.Get(MarketplaceSettingKeys.WsUrl);

            var requestXml = BuildQueryShipmentSoapEnvelope(userName, password, query.CargoBarcode.Trim());

            using var client = _httpClientFactory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, string.IsNullOrWhiteSpace(wsUrl) ? DefaultWsUrl : wsUrl)
            {
                Content = new StringContent(requestXml, Encoding.UTF8, "text/xml")
            };

            request.Headers.TryAddWithoutValidation("SOAPAction", "queryShipment");

            using var response = await client.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return MarketplaceToolResult.Fail(ProviderCode, ToolName, $"Yurtiçi API hata: {(int)response.StatusCode} - {content}");

            var wrapped = JsonSerializer.Serialize(new { soap = content });
            return MarketplaceToolResult.Ok(ProviderCode, ToolName, wrapped, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Yurtiçi takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private static string BuildQueryShipmentSoapEnvelope(string userName, string password, string cargoBarcode)
    {
        return $"""
<?xml version="1.0" encoding="utf-8"?>
<soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:tem="http://tempuri.org/">
  <soapenv:Header/>
  <soapenv:Body>
    <tem:queryShipment>
      <wsUserName>{System.Security.SecurityElement.Escape(userName)}</wsUserName>
      <wsPassword>{System.Security.SecurityElement.Escape(password)}</wsPassword>
      <wsLanguage>TR</wsLanguage>
      <keyType>0</keyType>
      <keys>
        <string>{System.Security.SecurityElement.Escape(cargoBarcode)}</string>
      </keys>
    </tem:queryShipment>
  </soapenv:Body>
</soapenv:Envelope>
""";
    }
}
