using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Website.RateLimit;

/// <summary>
/// Bir ikas mağazasına giden istekler. ikas 10 saniyede en fazla 50 isteğe izin verir; son bir saatte hata oranı %25'i geçerse
/// mağazayı bir saat engeller, hatalar sürerse engel kalıcıya kadar uzar
/// (https://builders.ikas.com/docs/admin-api/rate-limits). Buradaki sınırlar onların altında tutulur.
/// </summary>
public sealed class IkasStoreTraffic(string storeName, TimeProvider timeProvider, ILogger logger)
{
    /// <summary>Yerelde açık API gibi aynı mağazaya istek atan başka süreçlere pay bırakır.</summary>
    private const int MaxRequests = 40;

    /// <summary>ikas 10 saniyeyi isteğin ona ulaştığı ana göre sayar; bir saniye ağ gecikmesinin payıdır.</summary>
    private static readonly TimeSpan RequestWindow = TimeSpan.FromSeconds(11);

    /// <summary>Az istekli saatte birkaç hata oranı hemen yükseltir; bu sayıya kadar ara verilmez.</summary>
    private const int MinFailures = 5;

    private const double MaxFailureRate = 0.20;
    private static readonly TimeSpan FailureWindow = TimeSpan.FromHours(1);

    /// <summary>Bundan kısa ara beklenir, uzunu bekletilmeden geri çevrilir.</summary>
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Hata oranı sınıra yaklaşınca verilen ara. Bağlantı bütünüyle bozuksa saatte 12 denemeye iner; ikas'ın uzun süreli ve
    /// kalıcı engelinin istek sayısına ulaşılmaz.
    /// </summary>
    public static readonly TimeSpan FailurePause = TimeSpan.FromMinutes(5);

    private readonly Lock _sync = new();

    // Bekleyenler geldikleri sırayla gönderilir.
    private readonly SemaphoreSlim _turn = new(1, 1);

    private readonly Queue<DateTimeOffset> _sentAt = new();
    private readonly Queue<DateTimeOffset> _responses = new();
    private readonly Queue<DateTimeOffset> _failures = new();
    private DateTimeOffset _pausedUntil = DateTimeOffset.MinValue;

    /// <summary>İsteğin sırasını bekler.</summary>
    /// <returns>Gönderilebiliyorsa null; mağazaya ara verildiyse aranın kalan süresi (istek gönderilmemelidir).</returns>
    public async Task<TimeSpan?> WaitTurnAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            while (true)
            {
                var wait = GetWait();
                if (wait > MaxWait)
                    return wait;
                if (wait <= TimeSpan.Zero)
                    return null;

                await Task.Delay(wait, timeProvider, cancellationToken);
            }
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>ikas'ın yanıtını (ya da yanıt alınamadığını) sayar.</summary>
    public void ReportResponse(bool isFailure)
    {
        lock (_sync)
        {
            var now = timeProvider.GetUtcNow();
            _responses.Enqueue(now);
            RemoveOlderThan(_responses, now - FailureWindow);
            if (isFailure)
                AddFailure();
        }
    }

    /// <summary>Başarılı sayılan yanıtın içinden hata çıktığını bildirir (GraphQL / MCP hatası 200 ile de döner).</summary>
    public void ReportFailure()
    {
        lock (_sync)
            AddFailure();
    }

    /// <summary>Mağazaya istek gönderimine ara verir; süren ara kısaltılmaz.</summary>
    public void Pause(TimeSpan duration)
    {
        lock (_sync)
        {
            var until = timeProvider.GetUtcNow() + duration;
            if (until > _pausedUntil)
                _pausedUntil = until;
        }
    }

    /// <summary>Sıradaki istek için beklenecek süre; beklenmeyecekse isteğin hakkını da düşer.</summary>
    private TimeSpan GetWait()
    {
        lock (_sync)
        {
            var now = timeProvider.GetUtcNow();
            if (_pausedUntil > now)
                return _pausedUntil - now;

            RemoveOlderThan(_sentAt, now - RequestWindow);
            if (_sentAt.Count >= MaxRequests)
                return _sentAt.Peek() + RequestWindow - now;

            _sentAt.Enqueue(now);
            return TimeSpan.Zero;
        }
    }

    private void AddFailure()
    {
        var now = timeProvider.GetUtcNow();
        _failures.Enqueue(now);
        RemoveOlderThan(_failures, now - FailureWindow);
        RemoveOlderThan(_responses, now - FailureWindow);

        if (_failures.Count < MinFailures || _failures.Count < _responses.Count * MaxFailureRate)
            return;

        logger.LogWarning(
            "İkas isteklerine {Minutes} dakika ara verildi: son bir saatte {Failures} / {Responses} istek hata aldı. Store={StoreName}",
            FailurePause.TotalMinutes, _failures.Count, _responses.Count, storeName);
        Pause(FailurePause);
    }

    private static void RemoveOlderThan(Queue<DateTimeOffset> times, DateTimeOffset limit)
    {
        while (times.TryPeek(out var oldest) && oldest <= limit)
            times.Dequeue();
    }
}
