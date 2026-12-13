using Ai.Application.DTOs.Ai;
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// LLM endpoint'lerine HTTP isteği atar. Global LLM slotu yalnızca istek süresince tutulur;
/// 429/5xx, bağlantı hatası ve timeout durumlarında üstel bekleme ile tekrar dener.
/// </summary>
public sealed class LlmHttpTransport : ILlmHttpTransport
{
    /// <summary>
    /// ServiceRegistration'da bağlantı havuzu ayarlarıyla kaydedilen named HttpClient.
    /// </summary>
    public const string HttpClientName = "ai-chat-llm";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAiChatConcurrencyLimiter _concurrencyLimiter;
    private readonly AiChatProcessingOptions _processingOptions;
    private readonly ILogger<LlmHttpTransport> _logger;

    public LlmHttpTransport(
        IHttpClientFactory httpClientFactory,
        IAiChatConcurrencyLimiter concurrencyLimiter,
        IOptions<AiChatProcessingOptions> processingOptions,
        ILogger<LlmHttpTransport> logger)
    {
        _httpClientFactory = httpClientFactory;
        _concurrencyLimiter = concurrencyLimiter;
        _processingOptions = processingOptions.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<LlmHttpResult> SendAsync(
        HttpMethod method,
        string url,
        string? json,
        string? apiKey,
        int timeoutSeconds,
        CancellationToken cancellationToken = default)
        => SendContentAsync(
            method, url, () => json is null ? null : new StringContent(json, Encoding.UTF8, "application/json"), apiKey, timeoutSeconds, cancellationToken);

    /// <inheritdoc />
    public async Task<LlmHttpResult> SendContentAsync(
        HttpMethod method,
        string url,
        Func<HttpContent?> createContent,
        string? apiKey,
        int timeoutSeconds,
        CancellationToken cancellationToken = default)
    {
        var maxRetries = Math.Max(0, _processingOptions.LlmMaxRetries);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var slot = await _concurrencyLimiter.AcquireLlmSlotAsync(cancellationToken);
                using var client = _httpClientFactory.CreateClient(HttpClientName);
                client.Timeout = TimeSpan.FromSeconds(Math.Max(5, timeoutSeconds));

                using var request = new HttpRequestMessage(method, url);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (!string.IsNullOrWhiteSpace(apiKey))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Content = createContent();

                var stopwatch = Stopwatch.StartNew();
                using var response = await client.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                stopwatch.Stop();

                var result = new LlmHttpResult(response.StatusCode, body, stopwatch.ElapsedMilliseconds);
                if (result.IsSuccess || attempt >= maxRetries || !IsRetryableStatus(response.StatusCode))
                    return result;

                var delay = ResolveRetryDelay(response.Headers.RetryAfter, attempt);
                _logger.LogWarning("LLM isteği {StatusCode} döndü; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", (int)response.StatusCode, delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
            catch (HttpRequestException ex) when (attempt < maxRetries)
            {
                var delay = ResolveRetryDelay(null, attempt);
                _logger.LogWarning(ex, "LLM bağlantı hatası; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested && attempt < maxRetries)
            {
                // HttpClient timeout (kullanıcı iptali değil)
                var delay = ResolveRetryDelay(null, attempt);
                _logger.LogWarning(ex, "LLM isteği zaman aşımına uğradı; {Delay}s sonra tekrar denenecek. Attempt={Attempt}", delay.TotalSeconds, attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    private static bool IsRetryableStatus(HttpStatusCode statusCode)
        => statusCode == HttpStatusCode.TooManyRequests || (int)statusCode >= 500;

    private static TimeSpan ResolveRetryDelay(RetryConditionHeaderValue? retryAfter, int attempt)
    {
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero && delta <= TimeSpan.FromSeconds(30))
            return delta;

        return TimeSpan.FromSeconds(Math.Pow(2, attempt));
    }
}
