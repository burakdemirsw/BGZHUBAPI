using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace Wms.Persistance.Concretes.Services.ItemImport.Webhook
{
    /// <summary>Aktarılacak ürün bildirimi; <c>ProductId</c> ürünün sitedeki numarasıdır (Ticimax ürün kartı, ikas ürün kimliği).</summary>
    internal sealed record WmsItemNotice(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode, string ProductId)
    {
        /// <summary>Sırada aynı ürün varsa yenisi eklenmez (site bir kayıtta birkaç bildirim gönderebilir).</summary>
        public string Key => $"{CompanyExtensionId:N}:{ProductId}";
    }

    /// <summary>
    /// WMS'e alınacak ürün bildirimlerinin sırası. Bildirim kısa bir süre bekletilir, sırada bekleyen aynı ürün ikinci kez eklenmez.
    /// Bildirimi alan istek hiçbir zaman beklemez. Sıra bellektedir: API yeniden başlarken sıradakiler kaybolur; kaçan değişikliği
    /// RAFTAKİP → Ayarlar'daki "Şimdi aktar" getirir.
    /// </summary>
    public sealed class WmsItemWebhookQueue
    {
        private const int Capacity = 10_000;

        /// <summary>Site bildirimi gönderip ürünü biraz sonra yazabilir; okuma bu kadar bekler.</summary>
        internal static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

        private readonly ConcurrentDictionary<string, byte> _pending = new();
        private readonly Channel<(WmsItemNotice Notice, DateTime DueDate)> _channel;

        public WmsItemWebhookQueue()
        {
            // Dolarsa en eski bildirim düşer.
            _channel = Channel.CreateBounded<(WmsItemNotice Notice, DateTime DueDate)>(
                new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest },
                dropped => _pending.TryRemove(dropped.Notice.Key, out _));
        }

        internal void Enqueue(WmsItemNotice notice)
        {
            if (!_pending.TryAdd(notice.Key, 0))
                return;

            if (!_channel.Writer.TryWrite((notice, DateTime.UtcNow + Delay)))
                _pending.TryRemove(notice.Key, out _);
        }

        /// <summary>Bildirim işlenmeye başlarken çağrılır; bundan sonra gelen aynı bildirim yeniden sıraya girer.</summary>
        internal void Release(WmsItemNotice notice) => _pending.TryRemove(notice.Key, out _);

        internal IAsyncEnumerable<(WmsItemNotice Notice, DateTime DueDate)> ReadAllAsync(CancellationToken cancellationToken)
            => _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
