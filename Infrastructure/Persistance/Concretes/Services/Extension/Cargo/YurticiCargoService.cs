using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Marketplace;
using Application.Services.Marketplace;
using Microsoft.Extensions.Logging;
using System.ServiceModel;
using System.Xml;
using YKSoap;

namespace Persistance.Concretes.Services.Extensions;

/// <summary>
/// Yurtiçi Kargo için GET odaklı okuma operasyonları.
/// </summary>
public class YurticiCargoService : IYurticiCargoService
{
    private const string ProviderCode = MarketplaceProviders.YurticiCargo;
    private const string ToolName = "yurtici_get_tracking";

    private readonly IMarketplaceCredentialProvider _credentialProvider;
    private readonly ILogger<YurticiCargoService> _logger;

    public YurticiCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        ILogger<YurticiCargoService> logger)
    {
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
            var userName = credentials.RequireAny(
                MarketplaceSettingKeys.ApiKeyGo,
                MarketplaceSettingKeys.ApiKeyAo,
                MarketplaceSettingKeys.UserName,
                MarketplaceSettingKeys.LegacyUserName);
            var password = credentials.RequireAny(
                MarketplaceSettingKeys.ApiSecretGo,
                MarketplaceSettingKeys.ApiSecretAo,
                MarketplaceSettingKeys.Password);
            var wsUrl = credentials.Get(MarketplaceSettingKeys.WsUrl);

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

                if (!string.Equals(result?.outFlag, "0", StringComparison.Ordinal))
                {
                    var errorMessage = details?.FirstOrDefault()?.errMessage;
                    if (string.IsNullOrWhiteSpace(errorMessage))
                        errorMessage = result?.outResult;

                    return MarketplaceToolResult.Fail(ProviderCode, ToolName, errorMessage ?? "Yurtiçi Kargo servisi hata döndürdü.");
                }

                var content = JsonSerializer.Serialize(response.queryShipmentResponse);
                return MarketplaceToolResult.Ok(ProviderCode, ToolName, content, details?.Length);
            }
            finally
            {
                SafeClose(client);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Yurtiçi takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
            return MarketplaceToolResult.Fail(ProviderCode, ToolName, ex.Message);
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
