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
using Extension.Application.Services.Marketplace;
using Extension.Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Persistance.Concretes.Services.Cargo;
/// <summary>
/// Kargo servisleri için ortak kimlik bilgisi, HTTP istek ve loglama fonksiyonlarını içeren taban sınıf.
/// </summary>
public abstract class BaseCargoService
{
    protected readonly IMarketplaceCredentialProvider CredentialProvider;
    protected readonly IHttpClientFactory? HttpClientFactory;
    protected readonly IExtensionRequestLogRepository ExtensionRequestLogRepository;
    protected readonly IExtensionRequestLogContextAccessor ContextAccessor;
    protected readonly ICargoLogService CargoLogService;

    protected BaseCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        ICargoLogService cargoLogService,
        IHttpClientFactory? httpClientFactory = null)
    {
        CredentialProvider = credentialProvider;
        ExtensionRequestLogRepository = extensionRequestLogRepository;
        ContextAccessor = contextAccessor;
        CargoLogService = cargoLogService;
        HttpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Kargo oluşturma akışı: istek doğrulama + ortak iskelet (süre, CargoLogs kaydı, hata sarmalama).
    /// Firma gönderiyi reddederse <paramref name="createAsync"/> AppErrors.CargoCreateFailed fırlatmalıdır.
    /// </summary>
    protected Task<CreateCargoResponse> RunCreateCargoAsync(
        Guid companyId,
        string providerCode,
        string providerName,
        string toolName,
        CreateCargoRequest request,
        Func<CargoOperationAttempt, Task<CreateCargoResponse>> createAsync)
        => RunCargoOperationAsync(
            new CargoOperationContext(companyId, providerCode, providerName, toolName, CargoLogOperationCodes.Create,
                request?.Order?.OrderNumber?.Trim(), request?.Order?.ReferenceId?.Trim()),
            request,
            () => ValidateCreateRequest(request!),
            createAsync,
            response => response.TrackingNumber,
            detail => AppErrors.CargoCreateFailed(providerName, detail));

    /// <summary>
    /// Kargo iptal akışı: istek doğrulama + ortak iskelet (süre, CargoLogs kaydı, hata sarmalama).
    /// Firma iptali reddederse <paramref name="cancelAsync"/> AppErrors.CargoCancelFailed fırlatmalıdır.
    /// </summary>
    protected Task<CancelCargoResponse> RunCancelCargoAsync(
        Guid companyId,
        string providerCode,
        string providerName,
        string toolName,
        CancelCargoRequest request,
        Func<CargoOperationAttempt, Task<CancelCargoResponse>> cancelAsync)
        => RunCargoOperationAsync(
            new CargoOperationContext(companyId, providerCode, providerName, toolName, CargoLogOperationCodes.Cancel,
                request?.OrderNumber?.Trim(), request?.ReferenceId?.Trim()),
            request,
            () => ValidateCancelRequest(request!),
            cancelAsync,
            _ => null,
            detail => AppErrors.CargoCancelFailed(providerName, detail));

    /// <summary>
    /// Yurtiçi/Sürat gibi gönderici (GO) ve alıcı (AO) ödemeli ayrı hesap kullanan firmalarda
    /// ödeme tipine göre doğru anahtarı döner. Gönderici ödemelide genel anahtarlar da kabul edilir.
    /// </summary>
    protected static string RequireByPaymentType(MarketplaceCredentials credentials, int paymentType, string[] senderKeys, string[] receiverKeys)
        => paymentType == 2 ? credentials.RequireAny(receiverKeys) : credentials.RequireAny(senderKeys);

    private async Task<TResponse> RunCargoOperationAsync<TRequest, TResponse>(
        CargoOperationContext context,
        TRequest? request,
        Action validate,
        Func<CargoOperationAttempt, Task<TResponse>> executeAsync,
        Func<TResponse, string?> trackingNumberSelector,
        Func<string?, AppException> toProviderError)
        where TRequest : class
    {
        var attempt = new CargoOperationAttempt { RequestJson = request is null ? null : JsonSerializer.Serialize(request) };
        var stopwatch = Stopwatch.StartNew();

        var isLocalContext = false;
        if (ContextAccessor.Current == null)
        {
            ContextAccessor.Set(context.CompanyId, context.ProviderCode, context.ToolName);
            isLocalContext = true;
        }

        try
        {
            validate();

            var response = await executeAsync(attempt);
            await LogAttemptAsync(context, attempt, stopwatch, trackingNumberSelector(response), null, null);
            return response;
        }
        catch (AppException ex)
        {
            await LogAttemptAsync(context, attempt, stopwatch, null, ex.ErrorCode, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            // Ağ, SOAP ve kimlik bilgisi hataları standart kargo hatasına çevrilir; asıl tip log'da kalır.
            await LogAttemptAsync(context, attempt, stopwatch, null, ex.GetType().Name, ex.Message);
            throw toProviderError(ex.Message);
        }
        finally
        {
            if (isLocalContext)
            {
                ContextAccessor.Clear();
            }
        }
    }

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

    private static void ValidateCancelRequest(CancelCargoRequest request)
    {
        if (request is null)
            throw AppErrors.CargoInvalidRequest("Kargo iptal isteği boş olamaz.");

        if (string.IsNullOrWhiteSpace(request.ReferenceId))
            throw AppErrors.CargoInvalidRequest("Zorunlu alanlar eksik: referenceId");

        if (request.PaymentType is not (1 or 2))
            throw AppErrors.CargoInvalidRequest("paymentType 1 (gönderici) veya 2 (alıcı) olmalıdır.");
    }

    private Task LogAttemptAsync(
        CargoOperationContext context,
        CargoOperationAttempt attempt,
        Stopwatch stopwatch,
        string? trackingNumber,
        string? errorCode,
        string? errorMessage)
    {
        stopwatch.Stop();
        return CargoLogService.LogAsync(new CargoLogEntry(
            context.CompanyId,
            context.ProviderCode,
            context.OperationCode,
            context.OrderNumber,
            context.ReferenceId,
            errorCode is null,
            trackingNumber,
            errorCode,
            errorMessage,
            attempt.RequestJson,
            attempt.ResponseJson,
            stopwatch.ElapsedMilliseconds));
    }

    /// <summary>
    /// Şirket için ilgili kargo sağlayıcı kimlik bilgilerini yükler.
    /// </summary>
    protected async Task<MarketplaceCredentials> GetCredentialsAsync(Guid companyId, string providerCode, CancellationToken cancellationToken)
    {
        return await CredentialProvider.GetCredentialsAsync(companyId, providerCode, cancellationToken);
    }

    /// <summary>
    /// Belirtilen url'e HTTP isteği gönderir ve cevabı döndürür.
    /// </summary>
    protected async Task<string> SendRequestAsync(
        string url,
        HttpMethod method,
        string? payload = null,
        Dictionary<string, string>? headers = null,
        AuthenticationHeaderValue? authHeader = null,
        CancellationToken cancellationToken = default)
    {
        if (HttpClientFactory == null)
            throw new InvalidOperationException("HttpClientFactory tanımlı değil.");

        using var client = HttpClientFactory.CreateClient("extension-http-logger");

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
    /// SOAP ve benzeri standart dışı çağrılar için istek ve yanıtı manuel olarak veri tabanına loglar.
    /// </summary>
    protected async Task LogExternalCallAsync(
        Guid companyId,
        string providerCode,
        string toolName,
        string requestBody,
        string? responseBody,
        bool isSuccess,
        string? errorMessage,
        long durationMs)
    {
        try
        {
            var startedAt = DateTime.UtcNow.AddMilliseconds(-durationMs);
            var now = DateTime.UtcNow;

            var log = new ExtensionRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ProviderCode = providerCode,
                ToolName = toolName,
                RequestJson = requestBody.Length > 10000 ? requestBody.Substring(0, 10000) : requestBody,
                ResponseJson = responseBody != null ? (responseBody.Length > 10000 ? responseBody.Substring(0, 10000) : responseBody) : null,
                IsSuccess = isSuccess,
                ErrorMessage = errorMessage != null ? (errorMessage.Length > 1000 ? errorMessage.Substring(0, 1000) : errorMessage) : null,
                RowCount = null,
                DurationMs = durationMs,
                CreatedDate = startedAt,
                UpdatedDate = now
            };

            await ExtensionRequestLogRepository.AddAsync(log);
            await ExtensionRequestLogRepository.SaveChangesAsync();
        }
        catch
        {
            // Loglama hatası ana akışı bozmasın
        }
    }
}
