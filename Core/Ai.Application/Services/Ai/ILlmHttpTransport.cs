using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// LLM sağlayıcılarına (OpenAI, Ollama, NVIDIA) ortak HTTP taşıma katmanı.
/// Global LLM eşzamanlılık slotu ve 429/5xx tekrar deneme politikası tek yerde uygulanır.
/// </summary>
public interface ILlmHttpTransport
{
    /// <summary>
    /// İsteği gönderir; json null ise gövdesiz (GET) istek atılır. apiKey verilirse Bearer olarak eklenir.
    /// HTTP hata durumunda exception fırlatmaz, durum kodu ve gövdeyi döner. Bağlantı hatası (HttpRequestException) ve
    /// zaman aşımı / iptal (OperationCanceledException) tekrar denemeler bitince fırlatılır.
    /// </summary>
    Task<LlmHttpResult> SendAsync(
        HttpMethod method,
        string url,
        string? json,
        string? apiKey,
        int timeoutSeconds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// JSON olmayan gövdeyi (örn. ses dosyası taşıyan form) aynı kurallarla gönderir. Gövde tekrar denemede yeniden
    /// okunamadığı için her denemede <paramref name="createContent"/> ile yeniden üretilir.
    /// </summary>
    Task<LlmHttpResult> SendContentAsync(
        HttpMethod method,
        string url,
        Func<HttpContent?> createContent,
        string? apiKey,
        int timeoutSeconds,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// LLM HTTP çağrısının ham sonucu.
/// </summary>
public readonly record struct LlmHttpResult(HttpStatusCode StatusCode, string Body, long DurationMs)
{
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;
}
