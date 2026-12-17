using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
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
using Microsoft.Extensions.DependencyInjection;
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

    /// <summary>Barkodu alınmamış siparişin iptali; sonuna referenceId eklenir.</summary>
    private const string CancelOrderUrl = "https://api.mngkargo.com.tr/mngapi/api/standardcmdapi/cancelorder/";

    /// <summary>Gönderi durumu; sonuna DHL'nin gönderi (takip) numarası eklenir.</summary>
    private const string ShipmentStatusByShipmentIdUrl = "https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatusByShipmentId/";

    /// <summary>Gönderi durumu; sonuna referenceId eklenir, gönderi numarasıyla sorulursa DHL 404 döner.</summary>
    private const string ShipmentStatusByReferenceUrl = "https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/getshipmentstatus/";

    /// <summary>Gönderi hareketleri; sonuna referenceId eklenir.</summary>
    private const string TrackShipmentUrl = "https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/trackshipment/";

    /// <summary>Gönderi hareketleri; sonuna DHL'nin gönderi (takip) numarası eklenir.</summary>
    private const string TrackShipmentByShipmentIdUrl = "https://api.mngkargo.com.tr/mngapi/api/standardqueryapi/trackshipmentByShipmentId/";
    private const string TrackToolName = "dhl_track_shipment";

    /// <summary>DHL tarihleri metin döner; önce Türkçe, okunamazsa kültürden bağımsız biçim denenir.</summary>
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");
    private readonly ILogger<DhlCargoService> _logger;

    public DhlCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IServiceScopeFactory scopeFactory,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<DhlCargoService> logger)
        : base(credentialProvider, scopeFactory, contextAccessor, cargoShipmentService, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// DHL gönderi durumunu getirir. DHL'nin gönderi (takip) numarası ve referans numarası için ayrı uçları
    /// vardır; hangisinin verildiği numaradan anlaşılmadığı için önce gönderi numarası, bulunamazsa referans
    /// numarası olarak sorulur.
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
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);
            var number = query.ShipmentId.Trim();

            string content;
            try
            {
                content = await SendRequestAsync(
                    ShipmentStatusByShipmentIdUrl + Uri.EscapeDataString(number), HttpMethod.Get, null, headers, authHeader, cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                content = await SendRequestAsync(
                    ShipmentStatusByReferenceUrl + Uri.EscapeDataString(number), HttpMethod.Get, null, headers, authHeader, cancellationToken);
            }

            return new DhlPackageStatusResponse
            {
                Statuses = ParseStatuses(content, number),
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
    /// Gönderinin hareketlerini referans numarasıyla getirir: standardqueryapi/trackshipment/{referenceId}.
    /// Hareketler ancak sipariş faturalaştıktan (gönderiye dönüştükten) sonra oluşur; gönderiye
    /// dönüşmemiş ya da DHL'de bulunmayan referansta DHL 404/400 döner ve boş liste döndürülür.
    /// Diğer hatalar (kimlik bilgisi, token, ağ) loglanıp fırlatılır. Hareketler DHL'nin sıra
    /// numarasına göre eskiden yeniye dizilir; sıra numarası okunamayan satır sona gider.
    /// </summary>
    public async Task<List<CargoShipmentMovement>> GetShipmentMovementsAsync(Guid companyId, string referenceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(referenceId))
            throw new ArgumentException("referenceId zorunludur.", nameof(referenceId));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, TrackToolName);
            isLocalContext = true;
        }

        try
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);

            var content = await SendRequestAsync(
                TrackShipmentUrl + Uri.EscapeDataString(referenceId.Trim()), HttpMethod.Get, null, headers, authHeader, cancellationToken);

            return ParseMovements(content);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            // Referans henüz gönderiye dönüşmemiş ya da DHL'de yok: hareket yoktur, hata değildir.
            return [];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "DHL gönderi hareketleri sorgusu başarısız. CompanyId={CompanyId}, ReferenceId={ReferenceId}", companyId, referenceId);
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
    /// Sitenin (Ticimax …) siparişe yazdığı takip numarasıyla gönderi hareketleri. Numaranın DHL'nin gönderi numarası mı,
    /// gönderi açılırken verilen referans mı olduğu belli olmadığı için önce referans (trackshipment), sonra gönderi numarası
    /// (trackshipmentByShipmentId) olarak sorulur. Hareket bulunamazsa gönderinin son durumu (getshipmentstatus…) tek hareket
    /// olarak döner; hiçbirinde yoksa boş liste. Bulunamayan numara (404 / 400) hata değildir; diğer hatalar loglanıp fırlatılır.
    /// </summary>
    public async Task<List<CargoShipmentMovement>> FindShipmentMovementsAsync(Guid companyId, string trackingNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
            throw new ArgumentException("trackingNumber zorunludur.", nameof(trackingNumber));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, TrackToolName);
            isLocalContext = true;
        }

        try
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);
            var number = trackingNumber.Trim();
            var escaped = Uri.EscapeDataString(number);

            foreach (var url in new[] { TrackShipmentUrl, TrackShipmentByShipmentIdUrl })
            {
                var content = await TryGetAsync(url + escaped, headers, authHeader, cancellationToken);
                var movements = content is null ? [] : ParseMovements(content);
                if (movements.Count > 0)
                    return movements;
            }

            foreach (var url in new[] { ShipmentStatusByShipmentIdUrl, ShipmentStatusByReferenceUrl })
            {
                var content = await TryGetAsync(url + escaped, headers, authHeader, cancellationToken);
                var status = content is null ? null : ParseStatuses(content, number).FirstOrDefault(s => s.StatusName is not null);
                if (status is not null)
                    return [ToMovement(status)];
            }

            return [];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "DHL takip numarasıyla gönderi hareketleri sorgusu başarısız. CompanyId={CompanyId}", companyId);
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

    /// <summary>GET isteği; DHL numarayı bulamazsa (404 / 400) null döner.</summary>
    private async Task<string?> TryGetAsync(
        string url, Dictionary<string, string> headers, AuthenticationHeaderValue authHeader, CancellationToken cancellationToken)
    {
        try
        {
            return await SendRequestAsync(url, HttpMethod.Get, null, headers, authHeader, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            return null;
        }
    }

    /// <summary>Hareketi olmayan gönderinin son durumu; teslim bilgisi yalnız teslim edildiyse yazılır.</summary>
    private static CargoShipmentMovement ToMovement(DhlShipmentStatus status)
    {
        var isDelivered = status.IsDelivered == true;
        return new CargoShipmentMovement(
            null,
            status.StatusName,
            ParseDate(status.StatusDate),
            null,
            null,
            isDelivered ? ParseDate(status.DeliveryDate) : null,
            isDelivered ? status.RecipientName : null);
    }

    /// <summary>
    /// Gönderi durumu cevabını okur. Henüz gönderi numarası oluşmamış kayıtta sorgulanan numara yazılır.
    /// </summary>
    private static List<DhlShipmentStatus> ParseStatuses(string content, string queriedNumber)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        using var document = JsonDocument.Parse(content);

        return ReadObjects(document.RootElement)
            .Select(element => new DhlShipmentStatus
            {
                ShipmentId = Clean(ReadText(element, "shipmentId")) ?? queriedNumber,
                StatusCode = Clean(ReadText(element, "shipmentStatusCode")),
                // shipmentStatus alt çizgili kod gibidir ("Transfer_Aşamasında"); ekranda açıklaması gösterilir.
                StatusName = Clean(ReadText(element, "shipmentStatusExplanation")) ?? Clean(ReadText(element, "shipmentStatus")),
                StatusDate = Clean(ReadText(element, "statusDateTime")),
                RecipientName = Clean(ReadText(element, "deliveryTo")),
                DeliveryDate = Clean(ReadText(element, "deliveryDateTime")),
                IsDelivered = ParseFlag(ReadText(element, "isDelivered"))
            })
            .ToList();
    }

    /// <summary>DHL evet / hayır alanlarını 1 / 0 ya da true / false döner; okunamayan değer null kalır.</summary>
    private static bool? ParseFlag(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "1" or "true" => true,
        "0" or "false" => false,
        _ => null
    };

    /// <summary>DHL sorgu uçları kaydı bazen dizi bazen tek nesne döner; iki biçim de liste olarak okunur.</summary>
    private static List<JsonElement> ReadObjects(JsonElement root) => root.ValueKind switch
    {
        JsonValueKind.Array => root.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList(),
        JsonValueKind.Object => [root],
        _ => []
    };

    /// <summary>
    /// trackshipment cevabı hareket dizisidir; tek nesne dönerse tek hareket sayılır. Alanlar bazen
    /// sayı bazen metin geldiği için tip bağımsız okunur.
    /// </summary>
    private static List<CargoShipmentMovement> ParseMovements(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return [];

        using var document = JsonDocument.Parse(content);

        return ReadObjects(document.RootElement)
            .Select(element => new CargoShipmentMovement(
                int.TryParse(ReadText(element, "eventSequence"), out var sequence) ? sequence : null,
                Clean(ReadText(element, "eventStatus")),
                ParseDate(ReadText(element, "eventDateTime")),
                Clean(ReadText(element, "location")),
                Clean(ReadText(element, "description")),
                ParseDate(ReadText(element, "deliveryDateTime")),
                Clean(ReadText(element, "deliveryTo"))))
            .OrderBy(movement => movement.Sequence ?? int.MaxValue)
            .ToList();
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return DateTime.TryParse(value, TurkishCulture, DateTimeStyles.None, out var parsed)
               || DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)
            ? parsed
            : null;
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// DHL'de gönderi (sipariş) oluşturur: standardcmdapi/createOrder. Barkod ayrı adımda (createbarcode) alınır.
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
    /// DHL'de iade gönderisi oluşturur: standardcmdapi/createReturnOrder. Normal gönderiden farkı,
    /// karşı taraf "shipper" olarak verilir ve firma müşteriye gönderilecek etiket adresini döner.
    /// </summary>
    public Task<CreateReturnCargoResponse> CreateReturnCargoAsync(Guid companyId, CreateReturnCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateReturnCargoAsync(companyId, ProviderCode, ProviderName, CreateReturnToolName, request, async attempt =>
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);

            var payload = JsonSerializer.Serialize(BuildCreateReturnOrderBody(request));
            attempt.RequestJson = payload;

            var content = await SendRequestAsync(CreateReturnOrderUrl, HttpMethod.Post, payload, headers, authHeader, cancellationToken);
            attempt.ResponseJson = content;

            return ParseReturnOrderResponse(request, content);
        });

    /// <summary>
    /// DHL gönderisini iptal eder. Barkod alınmış gönderi (shipmentId var) barcodecmdapi/cancelshipment ile,
    /// barkodu olmayan sipariş standardcmdapi/cancelorder/{referenceId} ile iptal edilir. İade siparişi
    /// (createReturnOrder) barkod adımından geçmediği için shipmentId'si hiç olmaz; cancelshipment ise
    /// shipmentId'yi zorunlu tutar (hata 4002 / 26113).
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var (headers, authHeader) = await AuthorizeAsync(companyId, cancellationToken);

            var referenceId = request.ReferenceId.Trim();
            var shipmentId = request.ShipmentId?.Trim();

            // DHL iki iptali de PUT ile alır; 2xx dışı cevap SendRequestAsync'te hata olarak fırlar.
            string content;
            if (string.IsNullOrEmpty(shipmentId))
            {
                // Gövde yok, referans rotada gider; log'da hangi çağrının yapıldığı görünsün.
                attempt.RequestJson = JsonSerializer.Serialize(new { referenceId });
                content = await SendRequestAsync(
                    CancelOrderUrl + Uri.EscapeDataString(referenceId), HttpMethod.Put, null, headers, authHeader, cancellationToken);
            }
            else
            {
                var payload = JsonSerializer.Serialize(new { referenceId, shipmentId });
                attempt.RequestJson = payload;
                content = await SendRequestAsync(CancelShipmentUrl, HttpMethod.Put, payload, headers, authHeader, cancellationToken);
            }

            attempt.ResponseJson = content;
            return new CancelCargoResponse(ProviderCode, referenceId, content);
        });

    /// <summary>
    /// Oluşturma ve iptalde ortak: şirketin DHL anahtarlarıyla token alır, IBM gateway header'larını hazırlar.
    /// </summary>
    private async Task<(Dictionary<string, string> Headers, AuthenticationHeaderValue AuthHeader)> AuthorizeAsync(Guid companyId, CancellationToken cancellationToken)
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
        return (headers, new AuthenticationHeaderValue("Bearer", token));
    }

    /// <summary>
    /// createReturnOrder gövdesi: order + orderPieceList + shipper. Paketi veren taraf siparişin
    /// müşterisidir ve istekle gelir (ad, teslimat adresi, il/ilçe, telefon); şirketin DHL ayarlarından
    /// hiçbir taraf bilgisi okunmaz. DHL müşteri numarası dolu olduğunda ad alanının boş olmasını
    /// ister (hata 26086), bu yüzden customerId hiçbir zaman gönderilmez; adres ve il zorunludur
    /// (hata 26074), ilçe boşsa il adı gönderilir.
    /// </summary>
    private static object BuildCreateReturnOrderBody(CreateReturnCargoRequest request)
    {
        var order = request.Order;
        var shipper = request.Shipper;
        var referenceId = order.ReferenceId.Trim().ToUpperInvariant();
        var cityName = Text(shipper.CityName).Trim();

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
                cityCode = shipper.CityCode,
                districtCode = shipper.DistrictCode,
                cityName,
                districtName = string.IsNullOrWhiteSpace(shipper.DistrictName) ? cityName : shipper.DistrictName.Trim(),
                address = Text(shipper.Address).Trim(),
                // DHL sözleşmesindeki alan adı "bussiness" yazımıyladır.
                bussinessPhoneNumber = Text(shipper.BusinessPhoneNumber),
                email = Text(shipper.Email),
                taxOffice = Text(shipper.TaxOffice),
                taxNumber = Text(shipper.TaxNumber),
                fullName = Text(shipper.FullName).Trim(),
                homePhoneNumber = Text(shipper.HomePhoneNumber),
                mobilePhoneNumber = Text(shipper.MobilePhoneNumber).Trim()
            }
        };
    }

    /// <summary>
    /// DHL taraf alanlarında null kabul etmez; değer yoksa boş metin gönderilir.
    /// </summary>
    private static string Text(string? value) => value ?? string.Empty;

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
            // Oturum açma yazma işlemi değildir ve şifre taşır; loglanmaz.
            var content = await SendRequestAsync("https://api.mngkargo.com.tr/mngapi/api/token", HttpMethod.Post, payload, headers, null, cancellationToken, isLogged: false);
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
