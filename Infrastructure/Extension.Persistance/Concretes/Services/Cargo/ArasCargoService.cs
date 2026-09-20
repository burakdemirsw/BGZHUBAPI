using System;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using ArasCargoSoap;
using ArasCustomerService;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Aras Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class ArasCargoService : BaseCargoService, IArasCargoService
{
    private const string ProviderCode = "arascargo";
    private const string ToolName = "aras_get_tracking";
    private readonly ILogger<ArasCargoService> _logger;

    public ArasCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ILogger<ArasCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor)
    {
        _logger = logger;
    }

    /// <summary>
    /// Aras Kargo takip bilgisini trackingNumber veya integrationCode ile getirir.
    /// </summary>
    public async Task<ArasTrackingResponse> GetTrackingAsync(Guid companyId, ArasTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var trackingNumber = query.TrackingNumber?.Trim();
        var integrationCode = query.IntegrationCode?.Trim();

        if (string.IsNullOrWhiteSpace(trackingNumber) && string.IsNullOrWhiteSpace(integrationCode))
            throw new ArgumentException("trackingNumber veya integrationCode zorunludur.", nameof(query));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var requestPayload = JsonSerializer.Serialize(query);
        ArasTrackingResponse? responseModel = null;
        string? errorMessage = null;

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");
            var customerCode = credentials.Require("customer_code");
            var wsUrl = credentials.Get("ws_url");

            if (!string.IsNullOrWhiteSpace(trackingNumber))
            {
                responseModel = await QueryByTrackingNumberAsync(userName, password, customerCode, trackingNumber, wsUrl);
            }
            else
            {
                responseModel = await QueryByIntegrationCodeAsync(userName, password, customerCode, integrationCode!, wsUrl);
            }

            return responseModel;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            _logger.LogError(ex, "Aras takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            throw;
        }
        finally
        {
            stopwatch.Stop();
            var responsePayload = responseModel != null ? JsonSerializer.Serialize(responseModel) : null;
            await LogExternalCallAsync(
                companyId,
                ProviderCode,
                ToolName,
                requestPayload,
                responsePayload,
                responseModel != null,
                errorMessage,
                stopwatch.ElapsedMilliseconds);
        }
    }

    private static async Task<ArasTrackingResponse> QueryByTrackingNumberAsync(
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
            throw new InvalidOperationException("Aras müşteri servisi boş cevap döndü.");

        return new ArasTrackingResponse
        {
            Source = "ArasCustomerService.GetQueryXML",
            QueryType = 14,
            TrackingNumber = trackingNumber,
            Xml = response.GetQueryXMLResult
        };
    }

    private static async Task<ArasTrackingResponse> QueryByIntegrationCodeAsync(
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
            throw new InvalidOperationException("Aras kargo servisi boş cevap döndü.");

        var schemaXml = result.Any is { Length: > 0 }
            ? string.Concat(result.Any.Select(x => x?.OuterXml))
            : null;

        var diffgramXml = result.Any1?.OuterXml;

        return new ArasTrackingResponse
        {
            Source = "ArasCargoSoap.GetCargoInfo",
            IntegrationCode = integrationCode,
            SchemaXml = schemaXml,
            DiffgramXml = diffgramXml,
            TableTypeName = result.tableTypeName,
            XmlNamespace = result.@namespace
        };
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
