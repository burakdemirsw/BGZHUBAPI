using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
using Extension.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Kargo servisleri için ortak kimlik bilgisi, HTTP istek ve loglama fonksiyonlarını içeren taban sınıf.
/// </summary>
public abstract class BaseCargoService
{
    protected readonly IMarketplaceCredentialProvider CredentialProvider;
    protected readonly IHttpClientFactory? HttpClientFactory;
    protected readonly IExtensionRequestLogContextAccessor ContextAccessor;
    protected readonly ICargoShipmentService CargoShipmentService;

    private const int MaxBodyLogLength = 10000;
    private const int MaxErrorLogLength = 1000;

    private readonly IServiceScopeFactory _scopeFactory;

    protected BaseCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IServiceScopeFactory scopeFactory,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoShipmentService cargoShipmentService,
        IHttpClientFactory? httpClientFactory = null)
    {
        CredentialProvider = credentialProvider;
        _scopeFactory = scopeFactory;
        ContextAccessor = contextAccessor;
        CargoShipmentService = cargoShipmentService;
        HttpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Kargo oluşturma akışı: istek doğrulama + ortak iskelet (hata sarmalama). Gönderi açılırsa
    /// CargoShipments'a yazılır. Firma gönderiyi reddederse <paramref name="createAsync"/>
    /// AppErrors.CargoCreateFailed fırlatmalıdır.
    /// </summary>
    protected async Task<CreateCargoResponse> RunCreateCargoAsync(
        Guid companyId,
        string providerCode,
        string providerName,
        string toolName,
        CreateCargoRequest request,
        Func<CargoOperationAttempt, Task<CreateCargoResponse>> createAsync)
    {
        var response = await RunCargoOperationAsync(
            new CargoOperationContext(companyId, providerCode, providerName, toolName),
            () => ValidateCreateRequest(request),
            createAsync,
            detail => AppErrors.CargoCreateFailed(providerName, detail));

        await RecordShipmentAsync(companyId, providerCode, request.Order, request.Pieces, isReturn: false,
            response.TrackingNumber, response.TrackingUrl, JoinZplBarcodes(response.ZplBarcodes));

        return response;
    }

    /// <summary>
    /// İade gönderisi oluşturma akışı: normal gönderiyle aynı iskelet, farkı gönderici (shipper)
    /// doğrulaması ve gönderinin iade olarak kaydedilmesidir.
    /// </summary>
    protected async Task<CreateReturnCargoResponse> RunCreateReturnCargoAsync(
        Guid companyId,
        string providerCode,
        string providerName,
        string toolName,
        CreateReturnCargoRequest request,
        Func<CargoOperationAttempt, Task<CreateReturnCargoResponse>> createAsync)
    {
        var response = await RunCargoOperationAsync(
            new CargoOperationContext(companyId, providerCode, providerName, toolName),
            () => ValidateCreateReturnRequest(request),
            createAsync,
            detail => AppErrors.CargoCreateFailed(providerName, detail));

        // İade ucunda takip numarası yerine fatura numarası, takip adresi yerine müşteriye
        // gönderilen etiket adresi döner; ikisi de aynı kolonlarda saklanır.
        await RecordShipmentAsync(companyId, providerCode, request.Order, request.Pieces, isReturn: true,
            response.OrderInvoiceId, response.ReturnLabelUrl, null);

        return response;
    }

    /// <summary>
    /// Kargo iptal akışı: istek doğrulama + ortak iskelet. İptal edilen gönderi yeni satır açmaz,
    /// CargoShipments'taki satır iptal olarak işaretlenir.
    /// </summary>
    protected async Task<CancelCargoResponse> RunCancelCargoAsync(
        Guid companyId,
        string providerCode,
        string providerName,
        string toolName,
        CancelCargoRequest request,
        Func<CargoOperationAttempt, Task<CancelCargoResponse>> cancelAsync)
    {
        var response = await RunCargoOperationAsync(
            new CargoOperationContext(companyId, providerCode, providerName, toolName),
            () => ValidateCancelRequest(request),
            cancelAsync,
            detail => AppErrors.CargoCancelFailed(providerName, detail));

        await CargoShipmentService.MarkCancelledAsync(companyId, providerCode, request.ReferenceId);

        return response;
    }

    /// <summary>
    /// Yurtiçi/Sürat gibi gönderici (GO) ve alıcı (AO) ödemeli ayrı hesap kullanan firmalarda
    /// ödeme tipine göre doğru anahtarı döner. Gönderici ödemelide genel anahtarlar da kabul edilir.
    /// </summary>
    protected static string RequireByPaymentType(MarketplaceCredentials credentials, int paymentType, string[] senderKeys, string[] receiverKeys)
        => paymentType == 2 ? credentials.RequireAny(receiverKeys) : credentials.RequireAny(senderKeys);

    private async Task<TResponse> RunCargoOperationAsync<TResponse>(
        CargoOperationContext context,
        Action validate,
        Func<CargoOperationAttempt, Task<TResponse>> executeAsync,
        Func<string?, AppException> toProviderError)
    {
        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(context.CompanyId, context.ProviderCode, context.ToolName);
            isLocalContext = true;
        }

        var attempt = new CargoOperationAttempt();
        var stopwatch = Stopwatch.StartNew();
        string? errorMessage = null;

        try
        {
            validate();
            return await executeAsync(attempt);
        }
        catch (AppException ex)
        {
            errorMessage = ex.Message;
            throw;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            // Ağ, SOAP ve kimlik bilgisi hataları standart kargo hatasına çevrilir; ham istek ve
            // cevap ExtensionRequestLogs'ta kalır.
            throw toProviderError(ex.Message);
        }
        finally
        {
            // HTTP firmalarını istek logu katmanı yazar; SOAP çağrısı oradan geçmez, kaydı burada yazılır.
            // Giden gövde yoksa firmaya istek gitmemiştir.
            if (HttpClientFactory is null && attempt.RequestJson is not null)
                await LogSoapOperationAsync(context, attempt, errorMessage, stopwatch.ElapsedMilliseconds);

            if (isLocalContext)
            {
                ContextAccessor.Clear();
            }
        }
    }

    /// <summary>
    /// Açılan gönderiyi CargoShipments'a yazar: parça sayısı, desi ve kg toplamı parçalardan gelir.
    /// </summary>
    private Task RecordShipmentAsync(
        Guid companyId,
        string providerCode,
        CargoOrderInfo order,
        IReadOnlyList<CargoPieceInfo> pieces,
        bool isReturn,
        string? trackingNumber,
        string? trackingUrl,
        string? barcodeZplCode)
        => CargoShipmentService.RecordAsync(new CargoShipmentEntry(
            companyId,
            providerCode,
            order.OrderNumber?.Trim(),
            order.ReferenceId.Trim(),
            isReturn,
            trackingNumber,
            trackingUrl,
            barcodeZplCode,
            order.PackagingType,
            order.PaymentType,
            order.IsCashOnDelivery,
            order.IsCashOnDelivery ? order.CodAmount : 0,
            pieces.Count,
            pieces.Sum(p => p.Desi),
            pieces.Sum(p => p.Kg)));

    /// <summary>
    /// Çok parçalı gönderide her parçanın etiketi ayrı döner; satır satır tek alanda saklanır.
    /// </summary>
    private static string? JoinZplBarcodes(IReadOnlyList<string> zplBarcodes)
        => zplBarcodes is { Count: > 0 } ? string.Join(Environment.NewLine, zplBarcodes) : null;

    private static void ValidateCreateRequest(CreateCargoRequest request)
    {
        if (request is null)
            throw AppErrors.CargoInvalidRequest("Kargo oluşturma isteği boş olamaz.");

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Order?.OrderNumber)) missing.Add("order.orderNumber");
        if (string.IsNullOrWhiteSpace(request.Order?.ReferenceId)) missing.Add("order.referenceId");
        if (string.IsNullOrWhiteSpace(request.Recipient?.FullName)) missing.Add("recipient.fullName");
        if (string.IsNullOrWhiteSpace(request.Recipient?.Address)) missing.Add("recipient.address");
        if (string.IsNullOrWhiteSpace(request.Recipient?.CityName)) missing.Add("recipient.cityName");
        if (string.IsNullOrWhiteSpace(request.Recipient?.DistrictName)) missing.Add("recipient.districtName");
        if (string.IsNullOrWhiteSpace(request.Recipient?.MobilePhoneNumber)) missing.Add("recipient.mobilePhoneNumber");
        if (request.Pieces is not { Count: > 0 }) missing.Add("pieces");

        if (missing.Count > 0)
            throw AppErrors.CargoInvalidRequest($"Zorunlu alanlar eksik: {string.Join(", ", missing)}");

        if (request.Order!.PaymentType is not (1 or 2))
            throw AppErrors.CargoInvalidRequest("order.paymentType 1 (gönderici) veya 2 (alıcı) olmalıdır.");

        if (request.Order.IsCashOnDelivery && request.Order.CodAmount <= 0)
            throw AppErrors.CargoInvalidRequest("Kapıda ödemeli gönderide order.codAmount sıfırdan büyük olmalıdır.");

        if (request.Pieces.Any(p => p.Desi < 0 || p.Kg < 0))
            throw AppErrors.CargoInvalidRequest("Parça desi/kg değeri negatif olamaz.");
    }

    /// <summary>
    /// İade gönderisinde gönderici ya müşteri numarasıyla ya da ad + adres + il/ilçe + bir telefonla verilir
    /// (DHL sözleşmesi). Diğer alanlar normal gönderiyle aynı kurallara tabidir.
    /// </summary>
    private static void ValidateCreateReturnRequest(CreateReturnCargoRequest request)
    {
        if (request is null)
            throw AppErrors.CargoInvalidRequest("İade kargosu oluşturma isteği boş olamaz.");

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Order?.OrderNumber)) missing.Add("order.orderNumber");
        if (string.IsNullOrWhiteSpace(request.Order?.ReferenceId)) missing.Add("order.referenceId");
        if (request.Pieces is not { Count: > 0 }) missing.Add("pieces");

        if (missing.Count > 0)
            throw AppErrors.CargoInvalidRequest($"Zorunlu alanlar eksik: {string.Join(", ", missing)}");

        var shipper = request.Shipper;
        var hasCustomerId = !string.IsNullOrWhiteSpace(shipper?.CustomerId);
        if (!hasCustomerId)
        {
            var shipperMissing = new List<string>();
            if (string.IsNullOrWhiteSpace(shipper?.FullName)) shipperMissing.Add("shipper.fullName");
            if (string.IsNullOrWhiteSpace(shipper?.Address)) shipperMissing.Add("shipper.address");
            if (string.IsNullOrWhiteSpace(shipper?.CityName) && shipper?.CityCode is not > 0) shipperMissing.Add("shipper.cityName");
            if (string.IsNullOrWhiteSpace(shipper?.DistrictName) && shipper?.DistrictCode is not > 0) shipperMissing.Add("shipper.districtName");

            var hasPhone = !string.IsNullOrWhiteSpace(shipper?.MobilePhoneNumber)
                        || !string.IsNullOrWhiteSpace(shipper?.HomePhoneNumber)
                        || !string.IsNullOrWhiteSpace(shipper?.BusinessPhoneNumber);
            if (!hasPhone) shipperMissing.Add("shipper.mobilePhoneNumber");

            if (shipperMissing.Count > 0)
                throw AppErrors.CargoInvalidRequest(
                    $"İade gönderisinde ya shipper.customerId ya da şu alanlar zorunludur: {string.Join(", ", shipperMissing)}");
        }

        if (request.Order!.PaymentType is not (1 or 2))
            throw AppErrors.CargoInvalidRequest("order.paymentType 1 (gönderici) veya 2 (alıcı) olmalıdır.");

        if (request.Pieces.Any(p => p.Desi < 0 || p.Kg < 0))
            throw AppErrors.CargoInvalidRequest("Parça desi/kg değeri negatif olamaz.");
    }

    private static void ValidateCancelRequest(CancelCargoRequest request)
    {
        if (request is null)
            throw AppErrors.CargoInvalidRequest("Kargo iptal isteği boş olamaz.");

        if (string.IsNullOrWhiteSpace(request.ReferenceId))
            throw AppErrors.CargoInvalidRequest("Zorunlu alanlar eksik: referenceId");

        if (request.PaymentType is not (1 or 2))
            throw AppErrors.CargoInvalidRequest("paymentType 1 (gönderici) veya 2 (alıcı) olmalıdır.");
    }

    /// <summary>
    /// Şirket için ilgili kargo sağlayıcı kimlik bilgilerini yükler.
    /// </summary>
    protected async Task<MarketplaceCredentials> GetCredentialsAsync(Guid companyId, string providerCode, CancellationToken cancellationToken)
    {
        return await CredentialProvider.GetCredentialsAsync(companyId, providerCode, cancellationToken);
    }

    /// <summary>
    /// Belirtilen url'e HTTP isteği gönderir ve cevabı döndürür. Oturum açma gibi yazma olmayan ve şifre taşıyan
    /// istekler <paramref name="isLogged"/> = false ile loglamasız istemciden gönderilir.
    /// </summary>
    protected async Task<string> SendRequestAsync(
        string url,
        HttpMethod method,
        string? payload = null,
        Dictionary<string, string>? headers = null,
        AuthenticationHeaderValue? authHeader = null,
        CancellationToken cancellationToken = default,
        bool isLogged = true)
    {
        if (HttpClientFactory == null)
            throw new InvalidOperationException("HttpClientFactory tanımlı değil.");

        using var client = isLogged ? HttpClientFactory.CreateClient("extension-http-logger") : HttpClientFactory.CreateClient();

        if (headers != null)
        {
            foreach (var header in headers)
            {
                client.DefaultRequestHeaders.Add(header.Key, header.Value);
            }
        }

        if (authHeader != null)
        {
            client.DefaultRequestHeaders.Authorization = authHeader;
        }

        using var request = new HttpRequestMessage(method, url);
        if (payload != null)
        {
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"API Hata: {(int)response.StatusCode} - {content}", null, response.StatusCode);
        }

        return content;
    }

    /// <summary>
    /// SOAP ile yapılan kargo oluşturma/iptal işlemini ExtensionRequestLogs'a yazar.
    /// </summary>
    private async Task LogSoapOperationAsync(CargoOperationContext context, CargoOperationAttempt attempt, string? errorMessage, long durationMs)
    {
        try
        {
            // Ayrı scope: log yazılamazsa çağıranın DbContext'inde bozuk kayıt takılı kalmasın.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IExtensionRequestLogRepository>();
            var now = DateTime.UtcNow;

            await repository.AddAsync(new ExtensionRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = context.CompanyId,
                ConversationId = ContextAccessor.Current?.ConversationId,
                ProviderCode = context.ProviderCode,
                ToolName = context.ToolName,
                RequestJson = Truncate(attempt.RequestJson, MaxBodyLogLength),
                ResponseJson = Truncate(attempt.ResponseJson, MaxBodyLogLength),
                IsSuccess = errorMessage is null,
                ErrorMessage = Truncate(errorMessage, MaxErrorLogLength),
                RowCount = null,
                DurationMs = durationMs,
                CreatedDate = now.AddMilliseconds(-durationMs),
                UpdatedDate = now
            });
            await repository.SaveChangesAsync();
        }
        catch
        {
            // Loglama hatası ana akışı bozmasın
        }
    }

    private static string? Truncate(string? value, int maxLength)
        => value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
