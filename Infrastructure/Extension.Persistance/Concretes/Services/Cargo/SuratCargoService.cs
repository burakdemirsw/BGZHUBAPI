using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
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
using SuratCargo;
using System.Text.Json;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Sürat Kargo gönderi oluşturma ve takip operasyonları (SOAP).
/// </summary>
public class SuratCargoService : BaseCargoService, ISuratCargoService
{
    private const string ProviderCode = "suratcargo";
    private const string ProviderName = "Sürat";
    private const string ToolName = "surat_get_tracking";
    private const string CreateToolName = "surat_create_cargo";
    private const string CancelToolName = "surat_cancel_cargo";
    private const string CreateSuccessCode = "016";
    private const string TrackingUrlFormat = "https://www.suratkargo.com.tr/KargoTakip/?kargotakipno={0}";
    private static readonly Regex ZplTrackingNumberRegex = new(@"FD>:(\d{11})\^FS", RegexOptions.Compiled);
    private readonly ILogger<SuratCargoService> _logger;

    public SuratCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        ILogger<SuratCargoService> logger)
        : base(credentialProvider, extensionRequestLogRepository, contextAccessor, cargoShipmentService)
    {
        _logger = logger;
    }

    /// <summary>
    /// Sürat Kargo gönderi takip bilgisini referenceId ile getirir.
    /// </summary>
    public async Task<SuratTrackingResponse> GetTrackingAsync(Guid companyId, SuratTrackingQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ReferenceId))
            throw new ArgumentException("referenceId zorunludur.", nameof(query));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var requestPayload = JsonSerializer.Serialize(query);
        SuratTrackingResponse? responseModel = null;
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
                "password_go",
                "password_ao",
                "api_secret_go",
                "api_secret_ao",
                "password");
            var wsUrl = credentials.Get("ws_url");

            var endpoint = servicesSoapClient.EndpointConfiguration.servicesSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new servicesSoapClient(endpoint)
                : new servicesSoapClient(endpoint, wsUrl.Trim());

            var response = await client.WebSiparisKoduAsync(userName, password, query.ReferenceId.Trim());

            var gonderiler = response?.Nodes?
                .Select(node => new SuratShipmentData
                {
                    KargoNo = node.Element("HalKargoNo")?.Value ?? node.Element("KargoNo")?.Value ?? node.Element("TakipNo")?.Value,
                    Durum = node.Element("SonDurum")?.Value ?? node.Element("Durum")?.Value ?? node.Element("HareketTipi")?.Value,
                    AliciAdi = node.Element("AliciAliciAdi")?.Value ?? node.Element("AliciAdi")?.Value,
                    GondericiAdi = node.Element("GonderenSubeAdi")?.Value ?? node.Element("GondericiAdi")?.Value
                })
                .Where(x => x.KargoNo != null || x.Durum != null)
                .ToList();

            responseModel = new SuratTrackingResponse
            {
                Gonderiler = gonderiler
            };

            return responseModel;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            _logger.LogError(ex, "Sürat takip sorgusu başarısız. CompanyId={CompanyId}", companyId);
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
    /// Sürat'ta gönderi ve barkod oluşturur (SOAP OrtakBarkodOlustur). Gönderici ödemelide GO, alıcı ödemelide AO hesabı kullanılır.
    /// </summary>
    public Task<CreateCargoResponse> CreateCargoAsync(Guid companyId, CreateCargoRequest request, CancellationToken cancellationToken = default)
        => RunCreateCargoAsync(companyId, ProviderCode, ProviderName, CreateToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var paymentType = request.Order.PaymentType;
            var userName = RequireByPaymentType(credentials, paymentType, ["api_key_go", "user_name", "username"], ["api_key_ao"]);
            var password = RequireByPaymentType(credentials, paymentType, ["password_go", "api_secret_go", "password"], ["password_ao", "api_secret_ao"]);
            var wsUrl = credentials.Get("ws_url");

            var shipment = BuildShipment(request);
            attempt.RequestJson = JsonSerializer.Serialize(shipment);

            var endpoint = servicesSoapClient.EndpointConfiguration.servicesSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new servicesSoapClient(endpoint)
                : new servicesSoapClient(endpoint, wsUrl.Trim());

            var response = await client.OrtakBarkodOlusturAsync(userName, password, shipment).WaitAsync(cancellationToken);
            var zplBarcodes = response?.Barcode?.Select(b => b?.ToString()).OfType<string>().ToList() ?? [];
            attempt.ResponseJson = response is null
                ? null
                : JsonSerializer.Serialize(new { response.isError, response.Message, response.KargoTakipNo, Barcode = zplBarcodes });

            if (response is null)
                throw AppErrors.CargoCreateFailed(ProviderName, "Servis boş cevap döndü.");

            // Sürat başarıda "016" kodunu döner; diğer mesajlar red nedenidir.
            if (response.Message != CreateSuccessCode)
                throw AppErrors.CargoCreateFailed(ProviderName, response.Message);

            // Takip numarası ZPL'deki 11 haneli alandan okunur; bulunamazsa servisin KargoTakipNo'su kullanılır.
            var zplMatch = zplBarcodes.Count > 0 ? ZplTrackingNumberRegex.Match(zplBarcodes[0]) : Match.Empty;
            var trackingNumber = zplMatch.Success ? zplMatch.Groups[1].Value : response.KargoTakipNo;
            var trackingUrl = string.IsNullOrWhiteSpace(trackingNumber)
                ? null
                : string.Format(CultureInfo.InvariantCulture, TrackingUrlFormat, trackingNumber);

            return new CreateCargoResponse(
                ProviderCode,
                request.Order.OrderNumber.Trim(),
                request.Order.ReferenceId.Trim(),
                trackingNumber,
                trackingUrl,
                zplBarcodes,
                attempt.ResponseJson);
        });

    /// <summary>
    /// Sürat gönderisini siler (SOAP GonderiSil, özel kargo takip no = ReferenceId).
    /// Sürat silmede kullanıcı adı yerine cari kodu ister; gönderi hangi hesapla (GO/AO) açıldıysa o hesabın cari kodu kullanılır.
    /// </summary>
    public Task<CancelCargoResponse> CancelCargoAsync(Guid companyId, CancelCargoRequest request, CancellationToken cancellationToken = default)
        => RunCancelCargoAsync(companyId, ProviderCode, ProviderName, CancelToolName, request, async attempt =>
        {
            var credentials = await GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
            var customerCode = RequireByPaymentType(credentials, request.PaymentType, ["customer_code_go", "customer_code"], ["customer_code_ao"]);
            var password = RequireByPaymentType(credentials, request.PaymentType, ["password_go", "api_secret_go", "password"], ["password_ao", "api_secret_ao"]);
            var wsUrl = credentials.Get("ws_url");

            var referenceId = request.ReferenceId.Trim();
            attempt.RequestJson = JsonSerializer.Serialize(new { ozelKargoTakipNo = referenceId });

            var endpoint = servicesSoapClient.EndpointConfiguration.servicesSoap;
            using var client = string.IsNullOrWhiteSpace(wsUrl)
                ? new servicesSoapClient(endpoint)
                : new servicesSoapClient(endpoint, wsUrl.Trim());

            // GonderiSil sonucu serbest metindir (başarı kodu belgelenmemiş); kaynak projedeki gibi boş olmayan cevap başarılı sayılır.
            var response = await client.GonderiSilAsync(customerCode, password, referenceId).WaitAsync(cancellationToken);
            attempt.ResponseJson = response;

            if (string.IsNullOrWhiteSpace(response))
                throw AppErrors.CargoCancelFailed(ProviderName, "Servis boş cevap döndü.");

            return new CancelCargoResponse(ProviderCode, referenceId, response);
        });

    private static GonderiModel BuildShipment(CreateCargoRequest request)
    {
        var order = request.Order;
        var recipient = request.Recipient;
        var referenceId = order.ReferenceId.Trim();
        var firstPiece = request.Pieces[0];

        return new GonderiModel
        {
            KisiKurum = recipient.FullName,
            SahisBirim = recipient.FullName,
            AliciAdresi = recipient.Address,
            Il = StripParenthesis(recipient.CityName),
            Ilce = StripParenthesis(recipient.DistrictName),
            TelefonCep = recipient.MobilePhoneNumber,
            TelefonEv = recipient.HomePhoneNumber,
            Email = recipient.Email,
            // Sürat: 1 dosya, 2 mi, 3 koli (paket ve koli koliye düşer).
            KargoTuru = order.PackagingType switch { 1 => 1, 2 => 2, _ => 3 },
            // Sürat: 1 gönderici, 2 alıcı öder.
            OdemeTipi = order.PaymentType == 1 ? 1 : 2,
            IrsaliyeSeriNo = order.IsCashOnDelivery ? Random.Shared.Next(10_000, 99_999).ToString(CultureInfo.InvariantCulture) : null,
            IrsaliyeSiraNo = order.IsCashOnDelivery ? Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L).ToString(CultureInfo.InvariantCulture) : null,
            ReferansNo = referenceId,
            OzelKargoTakipNo = referenceId,
            Adet = request.Pieces.Count,
            BirimDesi = firstPiece.Desi.ToString(CultureInfo.InvariantCulture),
            BirimKg = firstPiece.Kg.ToString(CultureInfo.InvariantCulture),
            KargoIcerigi = firstPiece.Content ?? order.Content,
            KapidanOdemeTutari = order.IsCashOnDelivery ? order.CodAmount.ToString(CultureInfo.InvariantCulture) : null,
            // Sürat: 1 nakit, 2 kredi kartı (POS). Belirtilmezse kaynak projedeki gibi POS.
            KapidanOdemeTahsilatTipi = order.IsCashPayment == true ? 1 : 2,
            TasimaSekli = 1,
            TeslimSekli = 1,
            GonderiSekli = 0,
            Pazaryerimi = 0
        };
    }

    // Sürat il/ilçe adında "KADIKÖY (İSTANBUL)" gibi parantezli ekleri tanımaz.
    private static string StripParenthesis(string value)
        => value.Contains('(') ? value.Split('(')[0].Trim() : value.Trim();
}
