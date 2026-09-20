using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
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

    protected BaseCargoService(
        IMarketplaceCredentialProvider credentialProvider,
        IExtensionRequestLogRepository extensionRequestLogRepository,
        IExtensionRequestLogContextAccessor contextAccessor,
        IHttpClientFactory? httpClientFactory = null)
    {
        CredentialProvider = credentialProvider;
        ExtensionRequestLogRepository = extensionRequestLogRepository;
        ContextAccessor = contextAccessor;
        HttpClientFactory = httpClientFactory;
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
            throw new HttpRequestException($"API Hata: {(int)response.StatusCode} - {content}");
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
