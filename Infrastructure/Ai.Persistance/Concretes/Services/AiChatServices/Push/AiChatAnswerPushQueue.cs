using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Push;

/// <summary>Bekleyen cevap ve görülüp görülmediğine bakılacağı an (UTC).</summary>
public sealed record PendingAnswerPush(AiChatAnswerPush Answer, DateTime DueDate);

/// <inheritdoc />
public sealed class AiChatAnswerPushQueue : IAiChatAnswerPushQueue
{
    private const int Capacity = 1000;

    // Cevabın ekrana ulaşıp görüldü işaretlenmesi için tanınan süre
    private static readonly TimeSpan SeenTimeout = TimeSpan.FromSeconds(10);

    // Dolarsa en eski bildirim düşer; cevabı üreten istek hiçbir zaman beklemez
    private readonly Channel<PendingAnswerPush> _channel = Channel.CreateBounded<PendingAnswerPush>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    /// <inheritdoc />
    public void Enqueue(AiChatAnswerPush answer) =>
        _channel.Writer.TryWrite(new PendingAnswerPush(answer, DateTime.UtcNow + SeenTimeout));

    public IAsyncEnumerable<PendingAnswerPush> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
