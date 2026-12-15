using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.TryOn;

/// <summary>Tahmini görsel işlerinin sırası (bellekte).</summary>
public sealed class StorefrontTryOnQueue : IStorefrontTryOnQueue
{
    /// <summary>Sıra bu kadar dolduysa sağlayıcı cevap vermiyordur; yeni iş alınmaz, ziyaretçiye "şu anda oluşturulamıyor" denir.</summary>
    private const int Capacity = 100;

    private readonly Channel<StorefrontTryOnJob> _channel = Channel.CreateBounded<StorefrontTryOnJob>(Capacity);

    public bool TryEnqueue(StorefrontTryOnJob job) => _channel.Writer.TryWrite(job);

    public IAsyncEnumerable<StorefrontTryOnJob> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}
