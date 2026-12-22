using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace.RateLimit;

/// <summary>
/// Trendyol, Hepsiburada ve Beymen'e giden isteklerin 429 (istek sınırı) yönetimi. 429 dönen istek işlenmemiştir: pazaryerinin
/// istediği süre (<c>Retry-After</c>, yoksa 10 sn) kısaysa beklenip bir kez daha gönderilir; uzunsa ya da ikinci deneme de
/// reddedilirse hesaba ara verilir ve ara bitene kadar o hesabın isteği gönderilmez, çağırana 429 döner. Böylece senkron,
/// otomatik cevaplama ve AI Sohbet sınırı aşılmış hesaba üst üste istek atmaz.
/// </summary>
public sealed class MarketplaceRateLimitHandler(
    MarketplaceRequestLimiter limiter,
    TimeProvider timeProvider,
    ILogger<MarketplaceRateLimitHandler> logger) : DelegatingHandler
{
    /// <summary>İsteği loglayan ve 429'u yöneten istemci; yalnız Trendyol, Hepsiburada ve Beymen servisleri kullanır.</summary>
    public const string ClientName = "marketplace-http-logger";

    private const int MaxAttempts = 2;
    private const int MaxLoggedBodyLength = 500;
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaxInlineWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RepeatedRejectionPause = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxPause = TimeSpan.FromHours(1);

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var accountKey = AccountKeyOf(request);
        for (var attempt = 1; ; attempt++)
        {
            var remaining = limiter.GetRemainingPause(accountKey);
            if (remaining > MaxInlineWait)
                return CreatePausedResponse(request, remaining);
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, timeProvider, cancellationToken);

            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
                return response;

            // Beklendikten sonra da reddedildiyse hesap bir süre dinlendirilir; üst üste denenmez.
            var pause = ReadRetryAfter(response) ?? DefaultRetryDelay;
            if (attempt >= MaxAttempts && pause < RepeatedRejectionPause)
                pause = RepeatedRejectionPause;

            limiter.Pause(accountKey, pause);
            await LogRejectedAsync(request, response, pause, cancellationToken);

            if (attempt >= MaxAttempts || pause > MaxInlineWait)
                return response;

            response.Dispose();
        }
    }

    /// <summary>Hesap: pazaryerinin adresi + kimlik bilgisinin özeti (bilgi kendisi tutulmaz). Aynı hesabın bütün istekleri aynı arayı paylaşır.</summary>
    private static string AccountKeyOf(HttpRequestMessage request)
    {
        var host = request.RequestUri?.Host ?? string.Empty;
        var authorization = request.Headers.Authorization?.ToString();
        if (string.IsNullOrEmpty(authorization))
            return host;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(authorization));
        return $"{host}:{Convert.ToHexString(hash, 0, 8)}";
    }

    private TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
        TimeSpan? delay = response.Headers.RetryAfter switch
        {
            { Delta: { } delta } => delta,
            { Date: { } date } => date - timeProvider.GetUtcNow(),
            _ => null,
        };
        return delay > TimeSpan.Zero ? TimeSpan.FromTicks(Math.Min(delay.Value.Ticks, MaxPause.Ticks)) : null;
    }

    /// <summary>Gövde arabelleğe alınır; çağıran yanıtı yine okuyabilir.</summary>
    private async Task LogRejectedAsync(HttpRequestMessage request, HttpResponseMessage response, TimeSpan pause, CancellationToken cancellationToken)
    {
        await response.Content.LoadIntoBufferAsync(cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning(
            "Pazaryeri istek sınırı (429), hesaba {Seconds} saniye ara verildi. Host={Host}, Path={Path}, Body={Body}",
            (int)Math.Ceiling(pause.TotalSeconds), request.RequestUri?.Host, request.RequestUri?.AbsolutePath,
            body.Length <= MaxLoggedBodyLength ? body : body[..MaxLoggedBodyLength]);
    }

    private static HttpResponseMessage CreatePausedResponse(HttpRequestMessage request, TimeSpan remaining)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            RequestMessage = request,
            Content = new StringContent(
                $"Pazaryerinin istek sınırı aşıldığı için bu hesaba istek gönderilmesine ara verildi; yaklaşık {Math.Max(1, Math.Ceiling(remaining.TotalMinutes))} dakika sonra yeniden deneyin."),
        };
        response.Headers.RetryAfter = new RetryConditionHeaderValue(remaining);
        return response;
    }
}
