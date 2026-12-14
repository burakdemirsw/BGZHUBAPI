using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website.RateLimit;

/// <summary>
/// ikas'a giden her isteği mağazanın istek sınırından geçirir (<see cref="IkasStoreTraffic"/>). 429 dönen istek işlenmemiştir:
/// beklenip bir kez daha gönderilir. Ara verilmiş mağazanın isteği gönderilmez, çağırana 429 döner.
/// </summary>
public sealed class IkasRateLimitHandler(
    IkasRequestLimiter limiter,
    TimeProvider timeProvider,
    ILogger<IkasRateLimitHandler> logger) : DelegatingHandler
{
    /// <summary>İsteği loglayan istemci (bkz. <c>ExtensionHttpRequestLoggingHandler</c>).</summary>
    public const string LoggedClientName = "ikas-http-logger";

    /// <summary>Gizli anahtar taşıyan istekler (oturum açma) için loglamasız istemci.</summary>
    public const string UnloggedClientName = "ikas-http";

    private const int MaxAttempts = 2;
    private const int MaxLoggedBodyLength = 500;
    private static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaxPause = TimeSpan.FromHours(1);

    private static readonly HttpRequestOptionsKey<string> StoreNameOption = new("ikas-store-name");

    /// <summary>İsteğin mağazasını yazar; yazılmamış istek gönderilmez.</summary>
    public static void SetStoreName(HttpRequestMessage request, string storeName) => request.Options.Set(StoreNameOption, storeName);

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(StoreNameOption, out var storeName))
            throw new InvalidOperationException("İkas isteğinin mağazası belirtilmedi; istek sınırı uygulanamaz.");

        var traffic = limiter.For(storeName);
        for (var attempt = 1; ; attempt++)
        {
            if (await traffic.WaitTurnAsync(cancellationToken) is { } remaining)
                return CreatePausedResponse(request, remaining);

            var response = await SendOnceAsync(request, traffic, cancellationToken);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
                return response;

            // Beklendikten sonra da reddedildiyse mağaza engellenmiş olabilir; üst üste denenmez.
            var pause = ReadRetryAfter(response) ?? DefaultRetryDelay;
            if (attempt >= MaxAttempts && pause < IkasStoreTraffic.FailurePause)
                pause = IkasStoreTraffic.FailurePause;

            await LogRejectedAsync(response, storeName, pause, cancellationToken);
            response.Dispose();
            traffic.Pause(pause);
        }
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpRequestMessage request, IkasStoreTraffic traffic, CancellationToken cancellationToken)
    {
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            traffic.ReportResponse(isFailure: !response.IsSuccessStatusCode);
            return response;
        }
        catch (HttpRequestException)
        {
            traffic.ReportResponse(isFailure: true);
            throw;
        }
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

    /// <summary>ikas kalan hakkın yanıtın neresinde yazdığını belgelemez; yanıt olduğu gibi loglanır.</summary>
    private async Task LogRejectedAsync(HttpResponseMessage response, string storeName, TimeSpan pause, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        logger.LogWarning(
            "İkas istek sınırı (429), {Seconds} saniye bekleniyor. Store={StoreName}, Headers={Headers}, Body={Body}",
            (int)pause.TotalSeconds, storeName, response.Headers.ToString(),
            body.Length <= MaxLoggedBodyLength ? body : body[..MaxLoggedBodyLength]);
    }

    private static HttpResponseMessage CreatePausedResponse(HttpRequestMessage request, TimeSpan remaining)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            RequestMessage = request,
            Content = new StringContent(
                $"İkas'ın istek sınırı aşılmasın diye isteklere ara verildi; yaklaşık {Math.Ceiling(remaining.TotalMinutes)} dakika sonra yeniden deneyin."),
        };
        response.Headers.RetryAfter = new RetryConditionHeaderValue(remaining);
        return response;
    }
}
