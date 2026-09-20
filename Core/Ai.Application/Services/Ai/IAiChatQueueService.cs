using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;

namespace Ai.Application.Services;

/// <summary>
/// AI Chat işleme kuyruğu. Webhook'lardan gelen mesajları tamponlar,
/// BackgroundService tarafından debounce ile toplu işlenir.
/// </summary>
public interface IAiChatQueueService
{
    /// <summary>
    /// Conversation için AI işleme talebini kuyruğa ekler.
    /// Birden fazla ardışık mesaj geldiğinde aynı ConversationId tekrar kuyruğa yazılır,
    /// consumer tarafında debounce ile birleştirilir.
    /// </summary>
    ValueTask EnqueueAsync(AiChatJob job, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kuyruktan bekleyen işleri okur. BackgroundService tarafından kullanılır.
    /// </summary>
    IAsyncEnumerable<AiChatJob> DequeueAllAsync(CancellationToken cancellationToken);
}
