using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Application.DTOs.PushNotification;
using Application.Services;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public sealed class NotificationSmsQueue : INotificationSmsQueue
    {
        private const int Capacity = 500;

        // Dolarsa en eski SMS düşer; yayınlayan iş hiçbir zaman beklemez
        private readonly Channel<NotificationSmsJob> _channel = Channel.CreateBounded<NotificationSmsJob>(
            new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        public void Enqueue(NotificationSmsJob job) => _channel.Writer.TryWrite(job);

        public IAsyncEnumerable<NotificationSmsJob> ReadAllAsync(CancellationToken cancellationToken) =>
            _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
