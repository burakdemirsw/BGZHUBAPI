using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using OrderSms.Application.Services;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <inheritdoc />
public sealed class OrderSmsWebhookQueue : IOrderSmsWebhookQueue
{
    private const int Capacity = 10_000;

    // Dolarsa en eski bildirim düşer; düşen bildirim kayıtta "bekliyor" kalır ve arka plan işi işler. Bildirimi alan
    // istek hiçbir zaman beklemez.
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest });

    public void Enqueue(Guid eventId) => _channel.Writer.TryWrite(eventId);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
