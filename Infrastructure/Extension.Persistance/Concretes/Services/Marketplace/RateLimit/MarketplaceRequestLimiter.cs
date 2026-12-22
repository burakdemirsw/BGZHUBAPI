using System;
using System.Collections.Concurrent;

namespace Extension.Persistance.Concretes.Services.Marketplace.RateLimit;

/// <summary>
/// Pazaryeri hesaplarının (Trendyol, Hepsiburada, Beymen) istek sınırı aralarının tek kaydıdır (singleton): soru senkronu,
/// otomatik cevaplama, AI Sohbet ve panel aynı hesabın arasına birlikte uyar. Hesap, pazaryerinin adresi ve kimlik bilgisiyle
/// ayrılır (bkz. <see cref="MarketplaceRateLimitHandler"/>).
/// </summary>
public sealed class MarketplaceRequestLimiter(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _pausedUntil = new(StringComparer.Ordinal);

    /// <summary>Hesabın arası bitmediyse kalan süre; ara yoksa <see cref="TimeSpan.Zero"/>.</summary>
    public TimeSpan GetRemainingPause(string accountKey)
    {
        if (!_pausedUntil.TryGetValue(accountKey, out var until))
            return TimeSpan.Zero;

        var remaining = until - timeProvider.GetUtcNow();
        if (remaining > TimeSpan.Zero)
            return remaining;

        _pausedUntil.TryRemove(new(accountKey, until));
        return TimeSpan.Zero;
    }

    /// <summary>Hesaba ara verir; daha uzun bir ara sürüyorsa o korunur.</summary>
    public void Pause(string accountKey, TimeSpan duration)
    {
        var until = timeProvider.GetUtcNow() + duration;
        _pausedUntil.AddOrUpdate(accountKey, until, (_, current) => current > until ? current : until);
    }
}
