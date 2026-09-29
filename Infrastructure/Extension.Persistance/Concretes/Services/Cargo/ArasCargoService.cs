using System;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using ArasCargoSoap;
using ArasCustomerService;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Aras Kargo gönderi oluşturma ve takip operasyonları.
/// </summary>
public class ArasCargoService : BaseCargoService, IArasCargoService
{
    private const string ProviderCode = "arascargo";
    private const string ProviderName = "Aras";
    private const string ToolName = "aras_get_tracking";
    private const string CreateToolName = "aras_create_cargo";
    private const string CancelToolName = "aras_cancel_cargo";
    private readonly ILogger<ArasCargoService> _logger;

    public ArasCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<ArasCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoShipmentService)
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

    /// <summary>
    /// Aras'ta gönderi oluşturur (SOAP SetOrder). IntegrationCode = ReferenceId; takip bu kodla yapılır.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");
            var wsUrl = credentials.Get("ws_url");

            var order = BuildOrder(request);
            // Kimlik bilgisi log'a düşmesin diye gövde, kullanıcı/şifre eklenmeden serileştirilir.
            attempt.RequestJson = JsonSerializer.Serialize(order);
            order.UserName = userName;
            order.Password = password;

            var endpoint = ServiceSoapClient.EndpointConfiguration.ServiceSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new ServiceSoapClient(endpoint)
                : new ServiceSoapClient(endpoint, wsUrl.Trim());

            var response = await client.SetOrderAsync(new SetOrderRequest([order], userName, password)).WaitAsync(cancellationToken);
            var result = response?.SetOrderResult?.FirstOrDefault();
            attempt.ResponseJson = result is null ? null : JsonSerializer.Serialize(result);

            if (result is null)
                throw AppErrors.CargoCreateFailed(ProviderName, "Servis boş cevap döndü.");

            // Aras'ta "0" başarılı, diğer kodlar ResultMessage ile açıklanan red nedenidir.
            if (result.ResultCode != "0")
                throw AppErrors.CargoCreateFailed(ProviderName, $"{result.ResultCode} - {result.ResultMessage}");

            var referenceId = request.Order.ReferenceId.Trim();
            return new CreateCargoResponse(ProviderCode, request.Order.OrderNumber.Trim(), referenceId, referenceId, null, [], attempt.ResponseJson);
        });

    /// <summary>
    /// Aras gönderisini iptal eder (SOAP CancelDispatch, IntegrationCode = ReferenceId).
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");
            var wsUrl = credentials.Get("ws_url");

            var integrationCode = request.ReferenceId.Trim();
            attempt.RequestJson = JsonSerializer.Serialize(new { integrationCode });

            var endpoint = ServiceSoapClient.EndpointConfiguration.ServiceSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new ServiceSoapClient(endpoint)
                : new ServiceSoapClient(endpoint, wsUrl.Trim());

            var response = await client.CancelDispatchAsync(new CancelDispatchRequest(userName, password, integrationCode)).WaitAsync(cancellationToken);
            var result = response?.CancelDispatchResult;
            attempt.ResponseJson = result is null ? null : JsonSerializer.Serialize(result);

            if (result is null)
                throw AppErrors.CargoCancelFailed(ProviderName, "Servis boş cevap döndü.");

            // Kaynak projede "0" dışı kodlar da başarılı sayılıp yerel kayıt siliniyordu; burada red nedeni hata olarak döner.
            if (result.ResultCode != "0")
                throw AppErrors.CargoCancelFailed(ProviderName, $"{result.ResultCode} - {result.ResultMessage}");

            return new CancelCargoResponse(ProviderCode, integrationCode, attempt.ResponseJson);
        });

    private static Order BuildOrder(CreateCargoRequest request)
    {
        var order = request.Order;
        var recipient = request.Recipient;
        var referenceId = order.ReferenceId.Trim();
        var pieces = request.Pieces;

        return new Order
        {
            TradingWaybillNumber = order.OrderNumber.Trim(),
            IntegrationCode = referenceId,
            ReceiverName = recipient.FullName,
            ReceiverAddress = recipient.Address,
            ReceiverPhone1 = recipient.MobilePhoneNumber,
            ReceiverPhone2 = recipient.HomePhoneNumber,
            ReceiverCityName = recipient.CityName,
            ReceiverTownName = recipient.DistrictName,
            Weight = pieces.Sum(p => p.Kg).ToString(CultureInfo.InvariantCulture),
            VolumetricWeight = pieces.Sum(p => p.Desi).ToString(CultureInfo.InvariantCulture),
            PayorTypeCode = order.PaymentType == 1 ? "1" : "2",
            IsCod = order.IsCashOnDelivery ? "1" : "0",
            CodAmount = order.IsCashOnDelivery ? order.CodAmount.ToString(CultureInfo.InvariantCulture) : "0",
            // Aras: 0 nakit, 1 kredi kartı. Belirtilmezse kaynak projedeki gibi kredi kartı.
            CodCollectionType = order.IsCashOnDelivery ? (order.IsCashPayment == true ? "0" : "1") : null,
            Description = order.Description,
            PieceCount = pieces.Count.ToString(CultureInfo.InvariantCulture),
            PieceDetails = pieces.Select((piece, index) => new PieceDetail
            {
                Description = piece.Content ?? order.Content,
                ProductNumber = piece.Content ?? order.Content,
                // Çok parçalı gönderide her parça ReferenceId + "0" + sıra barkodu alır (kaynak projedeki kural).
                BarcodeNumber = !string.IsNullOrWhiteSpace(piece.Barcode)
                    ? piece.Barcode.Trim()
                    : pieces.Count > 1 ? $"{referenceId}0{index}" : referenceId,
                Weight = piece.Kg.ToString(CultureInfo.InvariantCulture),
                VolumetricWeight = piece.Desi.ToString(CultureInfo.InvariantCulture)
            }).ToArray()
        };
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
