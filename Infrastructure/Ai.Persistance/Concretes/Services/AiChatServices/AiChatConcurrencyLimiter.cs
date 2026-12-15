using Ai.Application.DTOs.Ai;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.Services;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Singleton eşzamanlılık sınırlayıcı.
/// Global sohbet/LLM slotları SemaphoreSlim ile, konuşma kilitleri referans sayımlı sözlükle tutulur;
/// böylece 10.000 konuşma için bellek kalıcı olarak büyümez.
/// </summary>
public sealed class AiChatConcurrencyLimiter : IAiChatConcurrencyLimiter, IDisposable
{
    private readonly SemaphoreSlim _chatSlots;
    private readonly SemaphoreSlim _llmSlots;
    private readonly Dictionary<Guid, ConversationLock> _conversationLocks = new();
    private readonly object _sync = new();

    public AiChatConcurrencyLimiter(IOptions<AiChatProcessingOptions> options)
    {
        var value = options.Value;
        var maxChats = Math.Max(1, value.MaxConcurrentChats);
        var maxLlmCalls = Math.Max(1, value.MaxConcurrentLlmCalls);

        _chatSlots = new SemaphoreSlim(maxChats, maxChats);
        _llmSlots = new SemaphoreSlim(maxLlmCalls, maxLlmCalls);
    }

    /// <inheritdoc />
    public Task<IDisposable> AcquireChatSlotAsync(CancellationToken cancellationToken = default)
        => AcquireAsync(_chatSlots, cancellationToken);

    /// <inheritdoc />
    public Task<IDisposable> AcquireLlmSlotAsync(CancellationToken cancellationToken = default)
        => AcquireAsync(_llmSlots, cancellationToken);

    /// <inheritdoc />
    public async Task<IDisposable> AcquireConversationLockAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        ConversationLock entry;

        lock (_sync)
        {
            if (!_conversationLocks.TryGetValue(conversationId, out entry!))
            {
                entry = new ConversationLock();
                _conversationLocks[conversationId] = entry;
            }

            entry.RefCount++;
        }

        try
        {
            await entry.Semaphore.WaitAsync(cancellationToken);
        }
        catch
        {
            ReleaseConversationReference(conversationId, entry);
            throw;
        }

        return new Releaser(() =>
        {
            entry.Semaphore.Release();
            ReleaseConversationReference(conversationId, entry);
        });
    }

    /// <inheritdoc />
    public bool IsConversationBusy(Guid conversationId)
    {
        lock (_sync)
            return _conversationLocks.ContainsKey(conversationId);
    }

    private static async Task<IDisposable> AcquireAsync(SemaphoreSlim semaphore, CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(() => semaphore.Release());
    }

    private void ReleaseConversationReference(Guid conversationId, ConversationLock entry)
    {
        lock (_sync)
        {
            entry.RefCount--;
            if (entry.RefCount > 0)
                return;

            _conversationLocks.Remove(conversationId);
            entry.Semaphore.Dispose();
        }
    }

    public void Dispose()
    {
        _chatSlots.Dispose();
        _llmSlots.Dispose();

        lock (_sync)
        {
            foreach (var entry in _conversationLocks.Values)
                entry.Semaphore.Dispose();

            _conversationLocks.Clear();
        }
    }

    private sealed class ConversationLock
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public int RefCount { get; set; }
    }

    /// <summary>
    /// Dispose'un birden fazla çağrılmasına karşı korumalı slot bırakıcı.
    /// </summary>
    private sealed class Releaser : IDisposable
    {
        private Action? _release;

        public Releaser(Action release) => _release = release;

        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
