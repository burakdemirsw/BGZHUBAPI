using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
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
/// Yurtiçi Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class YurticiCargoService : BaseCargoService, IYurticiCargoService
{
    private const string ProviderCode = "yurticicargo";
    private const string ToolName = "yurtici_get_tracking";
    private readonly ILogger<YurticiCargoService> _logger;

    public YurticiCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ILogger<YurticiCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor)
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
