using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;
using System.ServiceModel;
using System.Xml;
using YKSoap;
using System.Text.Json;
using Extension.Persistance.Concretes.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Yurtiçi Kargo gönderi oluşturma ve takip operasyonları.
/// </summary>
public class YurticiCargoService : BaseCargoService, IYurticiCargoService
{
    private const string ProviderCode = "yurticicargo";
    private const string ProviderName = "Yurtiçi";
    private const string ToolName = "yurtici_get_tracking";
    private const string CreateToolName = "yurtici_create_cargo";
    private const string CancelToolName = "yurtici_cancel_cargo";
    private readonly ILogger<YurticiCargoService> _logger;

    public YurticiCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<YurticiCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoShipmentService)
    {
        _logger = logger;
    }

    /// <summary>
    /// Yurtiçi Kargo gönderi takip bilgisini kargo barkodu ile getirir.
    /// </summary>
    public async Task<YurticiTrackingResponse> GetTrackingAsync(Guid companyId, YurticiTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.CargoBarcode))
            throw new ArgumentException("cargoBarcode zorunludur.", nameof(query));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var requestPayload = JsonSerializer.Serialize(query);
        YurticiTrackingResponse? responseModel = null;
        string? errorMessage = null;

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny(
                "api_key_go",
                "api_key_ao",
                "user_name",
                "username");
            var password = credentials.RequireAny(
                "api_secret_go",
                "api_secret_ao",
                "password");
            var wsUrl = credentials.Get("ws_url");

            var client = CreateClient(wsUrl);
            try
            {
                var request = new queryShipmentRequest
                {
                    queryShipment = new queryShipment
                    {
                        wsUserName = userName,
                        wsPassword = password,
                        wsLanguage = "TR",
                        keyType = 0,
                        keys = [query.CargoBarcode.Trim()]
                    }
                };

                var response = await client.queryShipmentAsync(request).WaitAsync(cancellationToken);
                var result = response.queryShipmentResponse?.ShippingDeliveryVO;
                var details = result?.shippingDeliveryDetailVO;

                responseModel = new YurticiTrackingResponse
                {
                    ShippingDeliveryVO = result == null ? null : new YurticiShippingDeliveryVO
                    {
                        OutFlag = result.outFlag,
                        OutResult = result.outResult,
                        ShippingDeliveryDetailVO = details?.Select(d => new YurticiShippingDeliveryDetailVO
                        {
                            CargoKey = d.cargoKey,
                            ErrMessage = d.errMessage,
                            OperationStatus = d.operationStatus
                        }).ToList()
                    }
                };

                return responseModel;
            }
            finally
            {
                SafeClose(client);
            }
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            _logger.LogError(ex, "Yurtiçi takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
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
    /// Yurtiçi'nde gönderi oluşturur (SOAP createShipment). Gönderici ödemelide GO, alıcı ödemelide AO hesabı kullanılır;
    /// cargoKey = ReferenceId, takip bu anahtarla yapılır.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var paymentType = request.Order.PaymentType;
            var userName = RequireByPaymentType(credentials, paymentType, ["api_key_go", "user_name", "username"], ["api_key_ao"]);
            var password = RequireByPaymentType(credentials, paymentType, ["api_secret_go", "password"], ["api_secret_ao"]);
            var wsUrl = credentials.Get("ws_url");

            var shippingOrder = BuildShippingOrder(request, credentials);
            attempt.RequestJson = JsonSerializer.Serialize(shippingOrder);

            var client = CreateClient(wsUrl);
            try
            {
                var soapRequest = new createShipmentRequest
                {
                    createShipment = new createShipment
                    {
                        wsUserName = userName,
                        wsPassword = password,
                        userLanguage = "TR",
                        ShippingOrderVO = [shippingOrder]
                    }
                };

                var response = await client.createShipmentAsync(soapRequest).WaitAsync(cancellationToken);
                var result = response.createShipmentResponse?.ShippingOrderResultVO;
                attempt.ResponseJson = result is null ? null : JsonSerializer.Serialize(result);

                if (result is null)
                    throw AppErrors.CargoCreateFailed(ProviderName, "Servis boş cevap döndü.");

                // outFlag "0" başarılı; hata detayı satır bazında (shippingOrderDetailVO.errMessage) gelir.
                if (result.outFlag != "0")
                {
                    var detailError = result.shippingOrderDetailVO?.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.errMessage))?.errMessage;
                    throw AppErrors.CargoCreateFailed(ProviderName, detailError ?? result.outResult);
                }

                var referenceId = request.Order.ReferenceId.Trim();
                return new CreateCargoResponse(ProviderCode, request.Order.OrderNumber.Trim(), referenceId, referenceId, null, [], attempt.ResponseJson);
            }
            finally
            {
                SafeClose(client);
            }
        });

    /// <summary>
    /// Yurtiçi gönderisini iptal eder (SOAP cancelShipment, cargoKey = ReferenceId).
    /// Gönderi hangi hesapla (GO/AO) açıldıysa aynı hesapla iptal edilir.
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = RequireByPaymentType(credentials, request.PaymentType, ["api_key_go", "user_name", "username"], ["api_key_ao"]);
            var password = RequireByPaymentType(credentials, request.PaymentType, ["api_secret_go", "password"], ["api_secret_ao"]);
            var wsUrl = credentials.Get("ws_url");

            var cargoKey = request.ReferenceId.Trim();
            attempt.RequestJson = JsonSerializer.Serialize(new { cargoKeys = new[] { cargoKey } });

            var client = CreateClient(wsUrl);
            try
            {
                var soapRequest = new cancelShipmentRequest
                {
                    cancelShipment = new cancelShipment
                    {
                        wsUserName = userName,
                        wsPassword = password,
                        userLanguage = "TR",
                        cargoKeys = [cargoKey]
                    }
                };

                var response = await client.cancelShipmentAsync(soapRequest).WaitAsync(cancellationToken);
                var result = response.cancelShipmentResponse?.ShippingOrderResultVO;
                attempt.ResponseJson = result is null ? null : JsonSerializer.Serialize(result);

                if (result is null)
                    throw AppErrors.CargoCancelFailed(ProviderName, "Servis boş cevap döndü.");

                if (result.outFlag != "0")
                {
                    var detailError = result.shippingCancelDetailVO?.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.errMessage))?.errMessage;
                    throw AppErrors.CargoCancelFailed(ProviderName, detailError ?? result.outResult);
                }

                return new CancelCargoResponse(ProviderCode, cargoKey, attempt.ResponseJson);
            }
            finally
            {
                SafeClose(client);
            }
        });

    private static ShippingOrderVO BuildShippingOrder(CreateCargoRequest request, MarketplaceCredentials credentials)
    {
        var order = request.Order;
        var recipient = request.Recipient;
        var referenceId = order.ReferenceId.Trim();

        var shippingOrder = new ShippingOrderVO
        {
            cargoKey = referenceId,
            invoiceKey = referenceId,
            waybillNo = order.OrderNumber.Trim(),
            receiverCustName = recipient.FullName,
            receiverAddress = recipient.Address,
            cityName = recipient.CityName,
            townName = recipient.DistrictName,
            receiverPhone1 = recipient.MobilePhoneNumber,
            receiverPhone2 = recipient.HomePhoneNumber,
            emailAddress = recipient.Email,
            description = order.Description,
            // Gönderen firmanın vergi bilgileri şirket ayarından gelir (kaynak projede CompanyInfo'dan okunuyordu).
            taxNumber = credentials.Get("tax_number"),
            taxOfficeName = credentials.Get("tax_office_name"),
            taxOfficeId = long.TryParse(credentials.Get("tax_office_id"), out var taxOfficeId) ? taxOfficeId : 0,
            desi = request.Pieces.Sum(p => p.Desi),
            desiSpecified = true,
            kg = request.Pieces.Sum(p => p.Kg),
            kgSpecified = true,
            cargoCount = request.Pieces.Count
        };

        if (order.IsCashOnDelivery)
        {
            shippingOrder.ttInvoiceAmount = (double)order.CodAmount;
            shippingOrder.ttInvoiceAmountSpecified = true;
            shippingOrder.ttDocumentId = Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L);

            // Yurtiçi: ttCollectionType 0 nakit, 1 kredi kartı; kartta taksit kuralı (dc*) zorunludur.
            if (order.IsCashPayment == false)
            {
                shippingOrder.ttCollectionType = "1";
                shippingOrder.dcSelectedCredit = 1;
                shippingOrder.dcCreditRule = 1;
            }
            else
            {
                shippingOrder.ttCollectionType = "0";
            }
        }

        return shippingOrder;
    }

    private static ShippingOrderDispatcherServicesClient CreateClient(string? wsUrl)
    {
        if (string.IsNullOrWhiteSpace(wsUrl))
            return new ShippingOrderDispatcherServicesClient();

        var endpointAddress = new EndpointAddress(wsUrl);
        var binding = new BasicHttpBinding
        {
            MaxBufferSize = int.MaxValue,
            MaxReceivedMessageSize = int.MaxValue,
            ReaderQuotas = XmlDictionaryReaderQuotas.Max,
            AllowCookies = true
        };

        if (Uri.TryCreate(wsUrl, UriKind.Absolute, out var uri) && uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            binding.Security.Mode = BasicHttpSecurityMode.Transport;

        return new ShippingOrderDispatcherServicesClient(binding, endpointAddress);
    }

    private static void SafeClose(ShippingOrderDispatcherServicesClient client)
    {
        try
        {
            if (client.State == CommunicationState.Faulted)
            {
                client.Abort();
                return;
            }

            client.Close();
        }
        catch (CommunicationException)
        {
            client.Abort();
        }
        catch (TimeoutException)
        {
            client.Abort();
        }
    }
}
