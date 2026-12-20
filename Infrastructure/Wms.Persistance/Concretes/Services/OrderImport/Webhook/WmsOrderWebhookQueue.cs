using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace Wms.Persistance.Concretes.Services.OrderImport.Webhook
{
    /// <summary>Aktarılacak sipariş bildirimi; <c>OrderKey</c> siparişin sitedeki kimliği ya da numarasıdır.</summary>
    internal sealed record WmsOrderNotice(Guid CompanyId, Guid CompanyExtensionId, string ProviderCode, string OrderKey)
    {
        /// <summary>Sırada aynı sipariş varsa yenisi eklenmez (site "oluştu" ve "güncellendi"yi art arda bildirir).</summary>
        public string Key => $"{CompanyExtensionId:N}:{OrderKey}";
    }

    /// <summary>
    /// WMS'e alınacak sipariş bildirimlerinin sırası. Bildirim kısa bir süre bekletilir, sırada bekleyen aynı sipariş ikinci kez
    /// eklenmez. Bildirimi alan istek hiçbir zaman beklemez. Sıra bellektedir: API yeniden başlarken sıradakiler kaybolur,
    /// onları yedek tarama (WMS_ORDER_SYNC) tamamlar.
    /// </summary>
    public sealed class WmsOrderWebhookQueue
    {
        private const int Capacity = 10_000;

        /// <summary>Site bildirimi gönderip siparişi biraz sonra yazabilir; okuma bu kadar bekler.</summary>
        internal static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

        private readonly ConcurrentDictionary<string, byte> _pending = new();
        private readonly Channel<(WmsOrderNotice Notice, DateTime DueDate)> _channel;

        public WmsOrderWebhookQueue()
        {
            // Dolarsa en eski bildirim düşer; düşen siparişi yedek tarama bulur.
            _channel = Channel.CreateBounded<(WmsOrderNotice Notice, DateTime DueDate)>(
                new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest },
                dropped => _pending.TryRemove(dropped.Notice.Key, out _));
        }

        internal void Enqueue(WmsOrderNotice notice)
        {
            if (!_pending.TryAdd(notice.Key, 0))
                return;

            if (!_channel.Writer.TryWrite((notice, DateTime.UtcNow + Delay)))
                _pending.TryRemove(notice.Key, out _);
        }

        /// <summary>Bildirim işlenmeye başlarken çağrılır; bundan sonra gelen aynı bildirim yeniden sıraya girer.</summary>
        internal void Release(WmsOrderNotice notice) => _pending.TryRemove(notice.Key, out _);

        internal IAsyncEnumerable<(WmsOrderNotice Notice, DateTime DueDate)> ReadAllAsync(CancellationToken cancellationToken)
            => _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
