using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Application.DTOs.PushNotification;
using Application.Services;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class PushQueue : IPushQueue
    {
        private const int Capacity = 1000;

        // Dolarsa en eski bildirim düşer; yayınlayan iş hiçbir zaman beklemez
        private readonly Channel<PushJob> _channel = Channel.CreateBounded<PushJob>(
            new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        public void Enqueue(PushJob job) => _channel.Writer.TryWrite(job);

        public IAsyncEnumerable<PushJob> ReadAllAsync(CancellationToken cancellationToken) =>
            _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
