using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
using Ai.Application.Services;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Channel&lt;T&gt; tabanlı AI Chat kuyruğu.
/// Bounded channel ile backpressure sağlar, lock-free thread-safe yapıdır.
/// Kapasite AiChatProcessing:QueueCapacity ile ayarlanır.
/// </summary>
public sealed class AiChatQueueService : IAiChatQueueService
{
    private readonly Channel<AiChatJob> _channel;

    public AiChatQueueService(IOptions<AiChatProcessingOptions> options)
    {
        var channelOptions = new BoundedChannelOptions(Math.Max(1, options.Value.QueueCapacity))
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<AiChatJob>(channelOptions);
    }

    /// <inheritdoc />
    public ValueTask EnqueueAsync(AiChatJob job, CancellationToken cancellationToken = default)
        => _channel.Writer.WriteAsync(job, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<AiChatJob> DequeueAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var job in _channel.Reader.ReadAllAsync(cancellationToken))
            yield return job;
    }
}
