using System;
using System.IO;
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

    /// <summary>
    /// JSON isteği gönderir, yanıtı gelirken okur. Aynı kurallar geçerlidir; zaman aşımı yanıtın tamamını kapsar.
    /// </summary>
    /// <param name="readEvents">
    /// Başarılı yanıtın akışını okur ve gövdeyi döner; başarısız sonuç sunucu hatası (500) sayılır. Tekrar denemede yeniden çağrılır.
    /// </param>
    Task<LlmHttpResult> SendStreamAsync(
        string url,
        string json,
        string? apiKey,
        int timeoutSeconds,
        Func<Stream, CancellationToken, Task<LlmStreamResult>> readEvents,
        CancellationToken cancellationToken = default);
}

/// <summary>Akışla okunan yanıtın sonucu.</summary>
public readonly record struct LlmStreamResult(bool IsSuccess, string Body);

/// <summary>
/// LLM HTTP çağrısının ham sonucu.
/// </summary>
public readonly record struct LlmHttpResult(HttpStatusCode StatusCode, string Body, long DurationMs)
{
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;
}
