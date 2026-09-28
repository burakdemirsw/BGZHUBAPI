using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// MNG Kargo gönderi oluşturma ve takip operasyonları.
/// </summary>
public class MngCargoService : BaseCargoService, IMngCargoService
{
    private const string ProviderCode = "mngcargo";
    private const string ProviderName = "MNG";
    private const string ToolName = "mng_get_package_status";
    private const string CreateToolName = "mng_create_cargo";
    private const string CancelToolName = "mng_cancel_cargo";
    private const string CreateOrderUrl = "https://api.mngkargo.com.tr/mngapi/api/standardcmdapi/createOrder";
    private const string CancelShipmentUrl = "https://api.mngkargo.com.tr/mngapi/api/barcodecmdapi/cancelshipment";
    private readonly ILogger<MngCargoService> _logger;

    public MngCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoLogService cargoLogService,
        ILogger<MngCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoLogService, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// MNG gönderi durumunu shipmentId ile getirir.
    /// </summary>
    public async Task<MngPackageStatusResponse> GetPackageStatusAsync(Guid companyId, MngPackageStatusQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ShipmentId))
            throw new ArgumentException("shipmentId zorunludur.", nameof(query));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var apiKey = credentials.Require("api_key");
            var apiSecret = credentials.Require("api_secret");
            var customerNumber = credentials.Require("customer_number");
            var password = credentials.Require("password");

            var token = await CreateTokenAsync(apiKey, apiSecret, customerNumber, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("MNG token alınamadı.");

            var headers = new Dictionary<string, string>
            {
                { "X-IBM-Client-Id", apiKey.Trim() },
                { "X-IBM-Client-Secret", apiSecret }
            };
            var authHeader = new AuthenticationHeaderValue("Bearer", token);

            var requestUrl = $"https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatus/{Uri.EscapeDataString(query.ShipmentId.Trim())}";
            var content = await SendRequestAsync(requestUrl, HttpMethod.Get, null, headers, authHeader, cancellationToken);

            var statuses = JsonSerializer.Deserialize<List<MngShipmentStatus>>(content);

            return new MngPackageStatusResponse
            {
                Statuses = statuses,
                RawJson = content
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MNG paket durum sorgusu başarısız. CompanyId={CompanyId}", companyId);
            throw;
        }
        finally
        {
            if (isLocalContext)
            {
                ContextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// MNG'de gönderi (sipariş) oluşturur: standardcmdapi/createOrder. Barkod ayrı adımda (createbarcode) alınır.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);

            var payload = JsonSerializer.Serialize(BuildCreateOrderBody(request));
            attempt.RequestJson = payload;

            var content = await SendRequestAsync(CreateOrderUrl, HttpMethod.Post, payload, headers, authHeader, cancellationToken);
            attempt.ResponseJson = content;

            // Başarılı cevap [{ orderInvoiceId, orderInvoiceDetailId, shipperBranchCode }] dizisidir; boş dizi gönderinin açılmadığı anlamına gelir.
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() == 0)
                throw AppErrors.CargoCreateFailed(ProviderName, content);

            var referenceId = request.Order.ReferenceId.Trim();
            return new CreateCargoResponse(ProviderCode, request.Order.OrderNumber.Trim(), referenceId, null, null, [], content);
        });

    /// <summary>
    /// MNG gönderisini iptal eder: barcodecmdapi/cancelshipment (referenceId + barkod alındıysa shipmentId).
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);

            var payload = JsonSerializer.Serialize(new
            {
                referenceId = request.ReferenceId.Trim(),
                shipmentId = request.ShipmentId?.Trim()
            });
            attempt.RequestJson = payload;

            // MNG iptali PUT ile alır; 2xx dışı cevap SendRequestAsync'te hata olarak fırlar.
            var content = await SendRequestAsync(CancelShipmentUrl, HttpMethod.Put, payload, headers, authHeader, cancellationToken);
            attempt.ResponseJson = content;

            return new CancelCargoResponse(ProviderCode, request.ReferenceId.Trim(), content);
        });

    /// <summary>
    /// Oluşturma ve iptalde ortak: şirketin MNG anahtarlarıyla token alır, IBM gateway header'larını hazırlar.
    /// </summary>
    private async Task<(Dictionary<string, string> Headers, AuthenticationHeaderValue AuthHeader)> AuthorizeAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var apiKey = credentials.Require("api_key");
        var apiSecret = credentials.Require("api_secret");
        var customerNumber = credentials.Require("customer_number");
        var password = credentials.Require("password");

        var token = await CreateTokenAsync(apiKey, apiSecret, customerNumber, password, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("MNG token alınamadı.");

        var headers = new Dictionary<string, string>
        {
            { "X-IBM-Client-Id", apiKey.Trim() },
            { "X-IBM-Client-Secret", apiSecret }
        };
        return (headers, new AuthenticationHeaderValue("Bearer", token));
    }

    private static object BuildCreateOrderBody(CreateCargoRequest request)
    {
        var order = request.Order;
        var recipient = request.Recipient;
        var referenceId = order.ReferenceId.Trim();

        return new
        {
            order = new
            {
                referenceId,
                barcode = string.IsNullOrWhiteSpace(order.Barcode) ? referenceId : order.Barcode.Trim(),
                billOfLandingId = order.OrderNumber.Trim(),
                isCOD = order.IsCashOnDelivery ? 1 : 0,
                codAmount = order.IsCashOnDelivery ? order.CodAmount : 0,
                shipmentServiceType = order.ShipmentServiceType,
                packagingType = order.PackagingType,
                content = order.Content,
                smsPreference1 = order.SmsPreference1,
                smsPreference2 = order.SmsPreference2,
                smsPreference3 = order.SmsPreference3,
                paymentType = order.PaymentType,
                deliveryType = order.DeliveryType,
                description = order.Description,
                marketPlaceShortCode = order.MarketPlaceShortCode,
                marketPlaceSaleCode = order.MarketPlaceSaleCode
            },
            orderPieceList = request.Pieces.Select(p => new
            {
                barcode = p.Barcode,
                desi = p.Desi,
                kg = p.Kg,
                content = p.Content ?? order.Content
            }).ToList(),
            recipient = new
            {
                customerId = recipient.CustomerId,
                refCustomerId = recipient.RefCustomerId,
                cityCode = recipient.CityCode,
                districtCode = recipient.DistrictCode,
                cityName = recipient.CityName,
                districtName = recipient.DistrictName,
                address = recipient.Address,
                // MNG sözleşmesindeki alan adı "bussiness" yazımıyladır.
                bussinessPhoneNumber = recipient.BusinessPhoneNumber,
                email = recipient.Email,
                taxOffice = recipient.TaxOffice,
                taxNumber = recipient.TaxNumber,
                fullName = recipient.FullName,
                homePhoneNumber = recipient.HomePhoneNumber,
                mobilePhoneNumber = recipient.MobilePhoneNumber
            }
        };
    }

    private async Task<string?> CreateTokenAsync(string apiKey, string apiSecret, string customerNumber, string password, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>
        {
            { "X-IBM-Client-Id", apiKey.Trim() },
            { "X-IBM-Client-Secret", apiSecret }
        };

        var payload = JsonSerializer.Serialize(new
        {
            CustomerNumber = customerNumber,
            Password = password,
            IdentityType = 1
        });

        try
        {
            var content = await SendRequestAsync("https://api.mngkargo.com.tr/mngapi/api/token", HttpMethod.Post, payload, headers, null, cancellationToken);
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("jwt", out var jwtElement) &&
                jwtElement.ValueKind == JsonValueKind.String)
            {
                return jwtElement.GetString();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MNG token alma api çağrısı başarısız.");
        }

        return null;
    }
}
