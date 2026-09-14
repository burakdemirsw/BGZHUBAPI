using System;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using ArasCargoSoap;
using ArasCustomerService;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Aras Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class ArasCargoService : IArasCargoService
{
    private const string ProviderCode = MarketplaceProviders.ArasCargo;
    private const string ToolName = "aras_get_tracking";

    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<ArasCargoService> _logger;

    public ArasCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<ArasCargoService> logger)
    {
        _credentialProvider = credentialProvider;
        _logger = logger;
    }

    /// <summary>
    /// Aras Kargo takip bilgisini trackingNumber veya integrationCode ile getirir.
    /// </summary>
    public async Task<MarketplaceToolResult> GetTrackingAsync(Guid companyId, ArasTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var trackingNumber = query.TrackingNumber?.Trim();
        var integrationCode = query.IntegrationCode?.Trim();

        if (string.IsNullOrWhiteSpace(trackingNumber) && string.IsNullOrWhiteSpace(integrationCode))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "trackingNumber veya integrationCode zorunludur.");

        try
        {
            var credentials = await _credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny(MarketplaceSettingKeys.UserName, MarketplaceSettingKeys.LegacyUserName);
            var password = credentials.Require(MarketplaceSettingKeys.Password);
            var customerCode = credentials.Require(MarketplaceSettingKeys.CustomerCode);
            var wsUrl = credentials.Get(MarketplaceSettingKeys.WsUrl);

            if (!string.IsNullOrWhiteSpace(trackingNumber))
            {
                return await QueryByTrackingNumberAsync(userName, password, customerCode, trackingNumber, wsUrl);
            }

            return await QueryByIntegrationCodeAsync(userName, password, customerCode, integrationCode!, wsUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Aras takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
        }
    }

    private static async Task<MarketplaceToolResult> QueryByTrackingNumberAsync(
        string userName,
        string password,
        string customerCode,
        string trackingNumber,
        string? wsUrl)
    {
        var endpoint = ArasCargoIntegrationServiceClient.EndpointConfiguration.BasicHttpsBinding_IArasCargoIntegrationService;
        using var client = string.IsNullOrWhiteSpace(wsUrl)
            ? new ArasCargoIntegrationServiceClient(endpoint)
            : new ArasCargoIntegrationServiceClient(endpoint, wsUrl.Trim());

        var loginInfo = BuildLoginInfoXml(userName, password, customerCode);
        var queryInfo = BuildQueryInfoXml(14, "TrackingNumber", trackingNumber);
        var response = await client.GetQueryXMLAsync(loginInfo, queryInfo);

        if (string.IsNullOrWhiteSpace(response?.GetQueryXMLResult))
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "Aras müşteri servisi boş cevap döndü.");

        var payload = JsonSerializer.Serialize(new
        {
            source = "ArasCustomerService.GetQueryXML",
            queryType = 14,
            trackingNumber,
            xml = response.GetQueryXMLResult
        });

        return MarketplaceToolResult.Ok(ProviderCode, ToolName, payload, null);
    }

    private static async Task<MarketplaceToolResult> QueryByIntegrationCodeAsync(
        string userName,
        string password,
        string customerCode,
        string integrationCode,
        string? wsUrl)
    {
        var endpoint = ServiceSoapClient.EndpointConfiguration.ServiceSoap;
        using var client = string.IsNullOrWhiteSpace(wsUrl)
            ? new ServiceSoapClient(endpoint)
            : new ServiceSoapClient(endpoint, wsUrl.Trim());

        var request = new GetCargoInfoRequest
        {
            username = userName,
            password = password,
            customerCode = customerCode,
            integrationCode = integrationCode
        };

        var response = await client.GetCargoInfoAsync(request);
        var result = response?.GetCargoInfoResult;

        if (result is null)
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, "Aras kargo servisi boş cevap döndü.");

        var schemaXml = result.Any is { Length: > 0 }
            ? string.Concat(result.Any.Select(x => x?.OuterXml))
            : null;

        var diffgramXml = result.Any1?.OuterXml;

        var payload = JsonSerializer.Serialize(new
        {
            source = "ArasCargoSoap.GetCargoInfo",
            integrationCode,
            schemaXml,
            diffgramXml,
            tableTypeName = result.tableTypeName,
            xmlNamespace = result.@namespace
        });

        return MarketplaceToolResult.Ok(ProviderCode, ToolName, payload, null);
    }

    private static string BuildLoginInfoXml(string userName, string password, string customerCode)
    {
        return $"<LoginInfo><UserName>{SecurityElement.Escape(userName)}</UserName><Password>{SecurityElement.Escape(password)}</Password><CustomerCode>{SecurityElement.Escape(customerCode)}</CustomerCode></LoginInfo>";
    }

    private static string BuildQueryInfoXml(int queryType, string keyName, string keyValue)
    {
        return $"<QueryInfo><QueryType>{queryType}</QueryType><{keyName}>{SecurityElement.Escape(keyValue)}</{keyName}></QueryInfo>";
    }
}
