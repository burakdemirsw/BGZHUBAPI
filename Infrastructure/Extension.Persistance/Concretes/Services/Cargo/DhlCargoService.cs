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
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// DHL Kargo gönderi oluşturma ve takip operasyonları. Marka DHL olmadan önce MNG Kargo'ydu;
/// entegrasyon aynı hesap ve aynı gateway (api.mngkargo.com.tr) üzerinden çalıştığı için
/// servis adresleri değişmemiştir.
/// </summary>
public class DhlCargoService : BaseCargoService, IDhlCargoService
{
    private const string ProviderCode = CargoProviderCodes.Dhl;
    private const string ProviderName = "DHL";
    private const string ToolName = "dhl_get_package_status";
    private const string CreateToolName = "dhl_create_cargo";
    private const string CreateReturnToolName = "dhl_create_return_cargo";
    private const string CancelToolName = "dhl_cancel_cargo";
    private const string CreateOrderUrl = "https://api.mngkargo.com.tr/mngapi/api/standardcmdapi/createOrder";
    private const string CreateReturnOrderUrl = "https://api.mngkargo.com.tr/mngapi/api/standardcmdapi/createReturnOrder";
    private const string CancelShipmentUrl = "https://api.mngkargo.com.tr/mngapi/api/barcodecmdapi/cancelshipment";
    private readonly ILogger<DhlCargoService> _logger;

    public DhlCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<DhlCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoShipmentService, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// DHL gönderi durumunu shipmentId ile getirir.
    /// </summary>
    public async Task<DhlPackageStatusResponse> GetPackageStatusAsync(Guid companyId, DhlPackageStatusQuery query, CancellationToken cancellationToken = default)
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
            var customerCode = credentials.Require("customer_code");
            var password = credentials.Require("password");

            var token = await CreateTokenAsync(apiKey, apiSecret, customerCode, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("DHL token alınamadı.");

            var headers = new Dictionary<string, string>
            {
                { "X-IBM-Client-Id", apiKey.Trim() },
                { "X-IBM-Client-Secret", apiSecret }
            };
            var authHeader = new AuthenticationHeaderValue("Bearer", token);

            var requestUrl = $"https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatus/{Uri.EscapeDataString(query.ShipmentId.Trim())}";
            var content = await SendRequestAsync(requestUrl, HttpMethod.Get, null, headers, authHeader, cancellationToken);

            var statuses = JsonSerializer.Deserialize<List<DhlShipmentStatus>>(content);

            return new DhlPackageStatusResponse
            {
                Statuses = statuses,
                RawJson = content
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DHL paket durum sorgusu başarısız. CompanyId={CompanyId}", companyId);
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
    /// DHL'de gönderi (sipariş) oluşturur: standardcmdapi/createOrder. Barkod ayrı adımda (createbarcode) alınır.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var (headers, authHeader, _) = await AuthorizeAsync(companyId, cancellationToken);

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
    /// DHL'de iade gönderisi oluşturur: standardcmdapi/createReturnOrder. Normal gönderiden farkı,
    /// karşı taraf "shipper" olarak verilir ve firma müşteriye gönderilecek etiket adresini döner.
    /// </summary>
    public Task<CreateReturnCargoResponse> CreateReturnCargoAsync(Guid companyId, CreateReturnCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateReturnCargoAsync(companyId, ProviderCode, ProviderName, CreateReturnToolName, request, async attempt =>
        {
            var (headers, authHeader, credentials) = await AuthorizeAsync(companyId, cancellationToken);

            var payload = JsonSerializer.Serialize(BuildCreateReturnOrderBody(request, credentials));
            attempt.RequestJson = payload;

            var content = await SendRequestAsync(CreateReturnOrderUrl, HttpMethod.Post, payload, headers, authHeader, cancellationToken);
            attempt.ResponseJson = content;

            return ParseReturnOrderResponse(request, content);
        });

    /// <summary>
    /// DHL gönderisini iptal eder: barcodecmdapi/cancelshipment (referenceId + barkod alındıysa shipmentId).
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var (headers, authHeader, _) = await AuthorizeAsync(companyId, cancellationToken);

            var payload = JsonSerializer.Serialize(new
            {
                referenceId = request.ReferenceId.Trim(),
                shipmentId = request.ShipmentId?.Trim()
            });
            attempt.RequestJson = payload;

            // DHL iptali PUT ile alır; 2xx dışı cevap SendRequestAsync'te hata olarak fırlar.
            var content = await SendRequestAsync(CancelShipmentUrl, HttpMethod.Put, payload, headers, authHeader, cancellationToken);
            attempt.ResponseJson = content;

            return new CancelCargoResponse(ProviderCode, request.ReferenceId.Trim(), content);
        });

    /// <summary>
    /// Oluşturma ve iptalde ortak: şirketin DHL anahtarlarıyla token alır, IBM gateway header'larını hazırlar.
    /// İade gönderisinde şirketin adresi de kimlik bilgilerinden okunduğu için ayarlar dışarı verilir.
    /// </summary>
    private async Task<(Dictionary<string, string> Headers, AuthenticationHeaderValue AuthHeader, MarketplaceCredentials Credentials)> AuthorizeAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var apiKey = credentials.Require("api_key");
        var apiSecret = credentials.Require("api_secret");
        var customerCode = credentials.Require("customer_code");
        var password = credentials.Require("password");

        var token = await CreateTokenAsync(apiKey, apiSecret, customerCode, password, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("DHL token alınamadı.");

        var headers = new Dictionary<string, string>
        {
            { "X-IBM-Client-Id", apiKey.Trim() },
            { "X-IBM-Client-Secret", apiSecret }
        };
        return (headers, new AuthenticationHeaderValue("Bearer", token), credentials);
    }

    /// <summary>
    /// createReturnOrder gövdesi: order + orderPieceList + shipper. Taraf her zaman ad ve adres
    /// bilgisiyle bildirilir: DHL müşteri numarası dolu olduğunda ad alanının boş olmasını ister
    /// (hata 26086), bu yüzden customerId hiçbir zaman gönderilmez.
    /// İade gönderisinde paketi teslim alacak taraf şirketin kendisidir; adresi belgede tekrar
    /// edilmez, şirketin DHL ayarlarından (company_*) okunur.
    /// </summary>
    private static object BuildCreateReturnOrderBody(CreateReturnCargoRequest request, MarketplaceCredentials credentials)
    {
        var order = request.Order;
        var shipper = request.Shipper;
        var referenceId = order.ReferenceId.Trim().ToUpperInvariant();

        // Şirketin adresi belgede taşınmaz; istekte verilmediyse DHL ayarlarından okunur.
        // Adres ve il zorunludur (DHL 26074), ilçe verilmediyse il adı gönderilir.
        var address = Pick(shipper.Address, () => credentials.Require("company_address"));
        var cityName = Pick(shipper.CityName, () => credentials.Require("company_city"));
        var districtName = Pick(shipper.DistrictName, () => credentials.GetAny("company_district", "company_city"));
        var phone = Pick(shipper.MobilePhoneNumber, () => credentials.Get("company_phone"));

        return new
        {
            order = new
            {
                referenceId,
                // DHL barkodun referenceId ile aynı ve büyük harf olmasını ister.
                barcode = string.IsNullOrWhiteSpace(order.Barcode) ? referenceId : order.Barcode.Trim().ToUpperInvariant(),
                billOfLandingId = order.OrderNumber.Trim(),
                isCOD = order.IsCashOnDelivery ? 1 : 0,
                codAmount = order.IsCashOnDelivery ? order.CodAmount : 0,
                shipmentServiceType = order.ShipmentServiceType,
                packagingType = order.PackagingType,
                content = order.Content ?? string.Empty,
                smsPreference1 = order.SmsPreference1,
                smsPreference2 = order.SmsPreference2,
                smsPreference3 = order.SmsPreference3,
                paymentType = order.PaymentType,
                deliveryType = order.DeliveryType,
                description = order.Description ?? string.Empty,
                // DHL bu alanlarda null kabul etmez: pazaryeri gönderisi değilse boş metin beklenir (hata 26029).
                marketPlaceShortCode = order.MarketPlaceShortCode ?? string.Empty,
                marketPlaceSaleCode = order.MarketPlaceSaleCode ?? string.Empty,
                pudoId = string.Empty
            },
            orderPieceList = request.Pieces.Select(p => new
            {
                barcode = string.IsNullOrWhiteSpace(p.Barcode) ? referenceId : p.Barcode.Trim().ToUpperInvariant(),
                desi = p.Desi,
                kg = p.Kg,
                content = p.Content ?? order.Content ?? string.Empty
            }).ToList(),
            shipper = new
            {
                // DHL'de müşteri numarası her zaman boş gider: dolu olduğunda firma ad/adres
                // alanlarının boş olmasını ister (hata 26086), taraf ise adıyla bildirilir.
                customerId = (long?)null,
                refCustomerId = Text(shipper.RefCustomerId),
                cityCode = shipper.CityCode > 0 ? shipper.CityCode : ParseCode(credentials.Get("company_city_code")),
                districtCode = shipper.DistrictCode > 0 ? shipper.DistrictCode : ParseCode(credentials.Get("company_district_code")),
                cityName,
                districtName,
                address,
                // DHL sözleşmesindeki alan adı "bussiness" yazımıyladır.
                bussinessPhoneNumber = Pick(shipper.BusinessPhoneNumber, () => credentials.Get("company_phone")),
                email = Pick(shipper.Email, () => credentials.Get("company_email")),
                taxOffice = Pick(shipper.TaxOffice, () => credentials.Get("company_tax_office")),
                taxNumber = Pick(shipper.TaxNumber, () => credentials.Get("company_tax_number")),
                fullName = Pick(shipper.FullName, () => credentials.Get("company_name")),
                homePhoneNumber = Text(shipper.HomePhoneNumber),
                mobilePhoneNumber = phone
            }
        };
    }

    /// <summary>
    /// DHL taraf alanlarında null kabul etmez; değer yoksa boş metin gönderilir.
    /// </summary>
    private static string Text(string? value) => value ?? string.Empty;

    /// <summary>
    /// İstekte verilen değer esastır; verilmediyse şirketin DHL ayarındaki değere düşülür.
    /// Ayar yalnızca gerektiğinde okunur: istek doluysa zorunlu ayar aranmaz.
    /// </summary>
    private static string Pick(string? value, Func<string?> fallback)
        => string.IsNullOrWhiteSpace(value) ? Text(fallback()).Trim() : value.Trim();

    /// <summary>
    /// DHL il/ilçe kodu sayısaldır; tanımlı değilse 0 gönderilir, firma kodu addan çözer.
    /// </summary>
    private static int ParseCode(string? value)
        => int.TryParse(value?.Trim(), out var parsed) && parsed > 0 ? parsed : 0;

    /// <summary>
    /// Cevap tek nesne ya da tek elemanlı dizi olarak gelebilir; iade etiketi adresi
    /// (returnOrderLabelURL) yoksa gönderi açılmamış sayılır.
    /// </summary>
    private static CreateReturnCargoResponse ParseReturnOrderResponse(CreateReturnCargoRequest request, string content)
    {
        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            if (root.GetArrayLength() == 0)
                throw AppErrors.CargoCreateFailed(ProviderName, content);

            root = root[0];
        }

        if (root.ValueKind != JsonValueKind.Object)
            throw AppErrors.CargoCreateFailed(ProviderName, content);

        var labelUrl = ReadText(root, "returnOrderLabelURL") ?? ReadText(root, "returnOrderLabelUrl");
        var orderInvoiceId = ReadText(root, "orderInvoiceId");

        if (string.IsNullOrWhiteSpace(labelUrl) && string.IsNullOrWhiteSpace(orderInvoiceId))
            throw AppErrors.CargoCreateFailed(ProviderName, content);

        return new CreateReturnCargoResponse(
            ProviderCode,
            request.Order.OrderNumber.Trim(),
            request.Order.ReferenceId.Trim().ToUpperInvariant(),
            orderInvoiceId,
            ReadText(root, "orderInvoiceDetailId"),
            ReadText(root, "shipperBranchCode"),
            labelUrl,
            content);
    }

    /// <summary>DHL kimlik alanlarını bazen sayı bazen metin döndüğü için tip bağımsız okur.</summary>
    private static string? ReadText(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? (value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString())
            : null;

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
                content = order.Content ?? string.Empty,
                smsPreference1 = order.SmsPreference1,
                smsPreference2 = order.SmsPreference2,
                smsPreference3 = order.SmsPreference3,
                paymentType = order.PaymentType,
                deliveryType = order.DeliveryType,
                description = order.Description ?? string.Empty,
                // DHL bu alanlarda null kabul etmez: pazaryeri gönderisi değilse boş metin beklenir (hata 26029).
                marketPlaceShortCode = order.MarketPlaceShortCode ?? string.Empty,
                marketPlaceSaleCode = order.MarketPlaceSaleCode ?? string.Empty
            },
            orderPieceList = request.Pieces.Select(p => new
            {
                barcode = p.Barcode,
                desi = p.Desi,
                kg = p.Kg,
                content = p.Content ?? order.Content ?? string.Empty
            }).ToList(),
            recipient = new
            {
                // Müşteri numarası her zaman boş gider: dolu olduğunda DHL ad/adres alanlarının
                // boş olmasını ister (hata 26086), taraf ise adıyla bildirilir.
                customerId = (long?)null,
                refCustomerId = Text(recipient.RefCustomerId),
                cityCode = recipient.CityCode,
                districtCode = recipient.DistrictCode,
                cityName = Text(recipient.CityName),
                districtName = Text(recipient.DistrictName),
                address = Text(recipient.Address),
                // DHL sözleşmesindeki alan adı "bussiness" yazımıyladır.
                bussinessPhoneNumber = Text(recipient.BusinessPhoneNumber),
                email = Text(recipient.Email),
                taxOffice = Text(recipient.TaxOffice),
                taxNumber = Text(recipient.TaxNumber),
                fullName = Text(recipient.FullName),
                homePhoneNumber = Text(recipient.HomePhoneNumber),
                mobilePhoneNumber = Text(recipient.MobilePhoneNumber)
            }
        };
    }

    private async Task<string?> CreateTokenAsync(string apiKey, string apiSecret, string customerCode, string password, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>
        {
            { "X-IBM-Client-Id", apiKey.Trim() },
            { "X-IBM-Client-Secret", apiSecret }
        };

        var payload = JsonSerializer.Serialize(new
        {
            CustomerNumber = customerCode,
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
            _logger.LogError(ex, "DHL token alma api çağrısı başarısız.");
        }

        return null;
    }
}
