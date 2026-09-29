using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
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
/// Hepsijet gönderi oluşturma ve takip operasyonları.
/// </summary>
public class HepsijetCargoService : BaseCargoService, IHepsijetCargoService
{
    private const string ProviderCode = "hepsijetcargo";
    private const string ProviderName = "Hepsijet";
    private const string ToolName = "hepsijet_get_tracking";
    private const string CreateToolName = "hepsijet_create_cargo";
    private const string CancelToolName = "hepsijet_cancel_cargo";
    private const string CreateDeliveryUrl = "https://integration.hepsijet.com/delivery/sendDeliveryOrderEnhanced";
    private const string DeleteDeliveryUrl = "https://integration.hepsijet.com/rest/delivery/deleteDeliveryOrder/";
    private const string DefaultDeleteReason = "Müşteri İsteği Üzerine İptal Edildi";
    private const string TrackingUrlPrefix = "https://hepsijet.com/gonderi-takibi/";
    private const string TokenUrl = "https://integration.hepsijet.com/auth/getToken";
    private const string TrackUrl = "https://integration.hepsijet.com/delivery/integration/track";
    private readonly ILogger<HepsijetCargoService> _logger;

    public HepsijetCargoService(
        IHttpClientFactory httpClientFactory,
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<HepsijetCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoShipmentService, httpClientFactory)
    {
        _logger = logger;
    }

    /// <summary>
    /// Hepsijet takip bilgisini barkod ile getirir.
    /// </summary>
    public async Task<HepsijetTrackingData> GetTrackingAsync(Guid companyId, HepsijetTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.Barcode))
            throw new ArgumentException("barcode zorunludur.", nameof(query));

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(companyId, ProviderCode, ToolName);
            isLocalContext = true;
        }

        try
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");

            var token = await GetTokenAsync(userName, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("Hepsijet token alınamadı.");

            var headers = new Dictionary<string, string>
            {
                { "X-Auth-Token", token }
            };

            // Hepsijet gövde alanlarını camelCase bekler; HepsijetTrackingRequest üzerindeki JsonPropertyName bunu sağlar.
            var request = new HepsijetTrackingRequest
            {
                Barcodes = [query.Barcode.Trim()],
                IsTrackAdded = true
            };

            var content = await SendRequestAsync(
                TrackUrl,
                HttpMethod.Post,
                JsonSerializer.Serialize(request),
                headers,
                null,
                cancellationToken);

            var trackingData = JsonSerializer.Deserialize<HepsijetTrackingData>(content);
            return trackingData ?? new HepsijetTrackingData();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsijet takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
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
    /// Hepsijet'te gönderi oluşturur (delivery/sendDeliveryOrderEnhanced) ve ZPL barkodları döner.
    /// Gönderen firma bilgileri (firma adı/kodu, adres id, XDock, gönderen adresi) şirket ayarlarından okunur.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");

            var payload = JsonSerializer.Serialize(BuildDeliveryBody(request, credentials));
            attempt.RequestJson = payload;

            var token = await GetTokenAsync(userName, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw AppErrors.CargoCreateFailed(ProviderName, "Token alınamadı.");

            var headers = new Dictionary<string, string> { { "X-Auth-Token", token } };
            var content = await SendRequestAsync(CreateDeliveryUrl, HttpMethod.Post, payload, headers, null, cancellationToken);
            attempt.ResponseJson = content;

            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (!string.Equals(GetString(root, "status"), "OK", StringComparison.OrdinalIgnoreCase))
                throw AppErrors.CargoCreateFailed(ProviderName, content);

            var labels = root.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("zplBarcodeDTOList", out var list)
                && list.ValueKind == JsonValueKind.Array
                    ? list.EnumerateArray().ToList()
                    : [];

            var zplBarcodes = labels.Select(l => GetString(l, "zplBarcode")).OfType<string>().ToList();
            var referenceId = request.Order.ReferenceId.Trim();
            var trackingNumber = labels.Select(l => GetString(l, "barcodeNo")).FirstOrDefault(x => x != null) ?? referenceId;
            var trackingUrl = labels.Select(l => GetString(l, "trackingUrl")).FirstOrDefault(x => x != null)
                ?? TrackingUrlPrefix + request.Order.OrderNumber.Trim();

            return new CreateCargoResponse(ProviderCode, request.Order.OrderNumber.Trim(), referenceId, trackingNumber, trackingUrl, zplBarcodes, content);
        });

    /// <summary>
    /// Hepsijet gönderisini siler (rest/delivery/deleteDeliveryOrder/{customerDeliveryNo}, customerDeliveryNo = ReferenceId).
    /// Hepsijet'te zaten bulunmayan (404) gönderi silinmiş sayılır.
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var userName = credentials.RequireAny("user_name", "username");
            var password = credentials.Require("password");

            var referenceId = request.ReferenceId.Trim();
            var payload = JsonSerializer.Serialize(new
            {
                deleteReason = string.IsNullOrWhiteSpace(request.Reason) ? DefaultDeleteReason : request.Reason.Trim()
            });
            attempt.RequestJson = payload;

            var token = await GetTokenAsync(userName, password, cancellationToken);
            if (string.IsNullOrWhiteSpace(token))
                throw AppErrors.CargoCancelFailed(ProviderName, "Token alınamadı.");

            var headers = new Dictionary<string, string> { { "X-Auth-Token", token } };
            try
            {
                var content = await SendRequestAsync(
                    DeleteDeliveryUrl + Uri.EscapeDataString(referenceId),
                    HttpMethod.Post,
                    payload,
                    headers,
                    null,
                    cancellationToken);
                attempt.ResponseJson = content;

                // Hepsijet reddi 200 + status != OK olarak da dönebilir.
                var status = TryGetStatus(content);
                if (status != null && !string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase))
                    throw AppErrors.CargoCancelFailed(ProviderName, content);

                return new CancelCargoResponse(ProviderCode, referenceId, content);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                attempt.ResponseJson = ex.Message;
                return new CancelCargoResponse(ProviderCode, referenceId, ex.Message);
            }
        });

    private static string? TryGetStatus(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            return GetString(document.RootElement, "status");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static object BuildDeliveryBody(CreateCargoRequest request, MarketplaceCredentials credentials)
    {
        var order = request.Order;
        var recipient = request.Recipient;
        var referenceId = order.ReferenceId.Trim();
        var senderCity = credentials.Require("sender_city");

        // Hepsijet ad/soyadı ayrı ister: son kelime soyad, kalanı ad (tek kelimelik adda soyad boş kalır).
        var nameParts = recipient.FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var firstName = nameParts.Length > 1 ? string.Join(' ', nameParts[..^1]) : recipient.FullName.Trim();
        var lastName = nameParts.Length > 1 ? nameParts[^1] : string.Empty;

        return new
        {
            company = new
            {
                name = credentials.Require("company_name"),
                abbreviationCode = credentials.Require("abbreviation_code")
            },
            // Kapıda ödemeli gönderide hizmet türü "POD" olmalıdır.
            serviceType = order.IsCashOnDelivery ? new List<string> { "POD" } : [],
            delivery = new
            {
                deliveryDateOriginal = DateTime.Now.ToString("yyyy-MM-dd"),
                customerDeliveryNo = referenceId,
                customerOrderId = referenceId,
                deliveryType = "RETAIL",
                totalParcels = request.Pieces.Count,
                desi = request.Pieces.Sum(p => p.Desi),
                product = new { productCode = "HX_STD" },
                senderAddress = new
                {
                    companyAddressId = credentials.Require("company_address_id"),
                    country = new { name = "Türkiye" },
                    city = new { name = senderCity },
                    town = new { name = credentials.Get("sender_town") ?? senderCity },
                    addressLine1 = credentials.Require("sender_address")
                },
                recipientAddress = new
                {
                    companyAddressId = Guid.NewGuid().ToString(),
                    country = new { name = "Türkiye" },
                    city = new { name = recipient.CityName },
                    town = new { name = recipient.DistrictName },
                    district = new { name = recipient.DistrictName },
                    addressLine1 = recipient.Address
                },
                receiver = new
                {
                    companyCustomerId = recipient.CustomerId ?? Guid.NewGuid().ToString(),
                    firstName,
                    lastName,
                    phone1 = recipient.MobilePhoneNumber
                },
                recipientPerson = recipient.FullName,
                recipientPersonPhone1 = recipient.MobilePhoneNumber,
                currentXDock = new { abbreviationCode = credentials.Require("xdock_abbreviation_code") },
                deliveryAmountList = order.IsCashOnDelivery
                    ? new[] { new { amount = order.CodAmount, description = "Kapıda Ödeme Tutarı", type = "PRODUCT_AMOUNT", currency = "TRY" } }
                    : []
            }
        };
    }

    private static string? GetString(JsonElement element, string propertyName)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(propertyName, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private async Task<string?> GetTokenAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var authToken = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
        var authHeader = new AuthenticationHeaderValue("Basic", authToken);

        try
        {
            var content = await SendRequestAsync(
                TokenUrl,
                HttpMethod.Get,
                null,
                null,
                authHeader,
                cancellationToken);

            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!document.RootElement.TryGetProperty("data", out var dataElement) || dataElement.ValueKind != JsonValueKind.Object)
                return null;

            if (!dataElement.TryGetProperty("token", out var tokenElement) || tokenElement.ValueKind != JsonValueKind.String)
                return null;

            return tokenElement.GetString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hepsijet token alma api çağrısı başarısız.");
        }

        return null;
    }
}
