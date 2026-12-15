using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Storefront.Application.DTOs.Catalog;

namespace SmartAlerts.Persistance.Concretes.Services.Webhook;

internal enum SmartAlertNoticeKind
{
    /// <summary>Sitenin sipariş bildirimi; <see cref="SmartAlertNotice.Value"/> siparişin numarası ya da kimliği.</summary>
    Order,

    /// <summary>Sitenin ürün bildirimi; <see cref="SmartAlertNotice.Lookup"/> ürünün nasıl bulunacağı.</summary>
    Product,

    /// <summary>Sitenin bütün ürün listesinin okunması (site seçilince ya da Ürün listesini yenile'ye basılınca).</summary>
    ProductSync
}

/// <summary>İşlenecek bildirim.</summary>
internal sealed record SmartAlertNotice(
    SmartAlertNoticeKind Kind,
    Guid CompanyId,
    Guid CompanyExtensionId,
    string Value = "",
    StorefrontProductLookup? Lookup = null)
{
    /// <summary>Sırada aynı anahtarlı bildirim varsa yenisi eklenmez (aynı sipariş art arda bildirilebilir).</summary>
    public string Key => $"{Kind}:{CompanyExtensionId:N}:{Lookup?.Kind}:{Lookup?.Value ?? Value}";
}

/// <summary>
/// Akıllı Uyarılar'ın bildirim sırası. Site aynı değişikliği art arda bildirebilir (sipariş oluştu + sipariş güncellendi): bildirim
/// kısa bir süre bekletilir, sırada bekleyen aynı bildirim ikinci kez eklenmez. Bildirimi alan istek hiçbir zaman beklemez.
/// </summary>
public sealed class SmartAlertWebhookQueue
{
    private const int Capacity = 10_000;

    /// <summary>Site bildirimi gönderip veriyi biraz sonra yazabilir; okuma bu kadar bekler.</summary>
    internal static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, byte> _pending = new();
    private readonly Channel<(SmartAlertNotice Notice, DateTime DueDate)> _channel;

    public SmartAlertWebhookQueue()
    {
        // Dolarsa en eski bildirim düşer; düşen bildirimin değişikliği ürün listesi yenilenince bulunur.
        _channel = Channel.CreateBounded<(SmartAlertNotice Notice, DateTime DueDate)>(
            new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest },
            dropped => _pending.TryRemove(dropped.Notice.Key, out _));
    }

    internal void Enqueue(SmartAlertNotice notice)
    {
        if (!_pending.TryAdd(notice.Key, 0))
            return;

        var dueDate = notice.Kind == SmartAlertNoticeKind.ProductSync ? DateTime.UtcNow : DateTime.UtcNow + Delay;
        if (!_channel.Writer.TryWrite((notice, dueDate)))
            _pending.TryRemove(notice.Key, out _);
    }

    /// <summary>Bildirim işlenmeye başlarken çağrılır; bundan sonra gelen aynı bildirim yeniden sıraya girer.</summary>
    internal void Release(SmartAlertNotice notice) => _pending.TryRemove(notice.Key, out _);

    internal IAsyncEnumerable<(SmartAlertNotice Notice, DateTime DueDate)> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}
