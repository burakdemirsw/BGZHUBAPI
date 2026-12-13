using System;
using System.Collections.Concurrent;
using Storefront.Application.Services;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
/// <remarks>Tek örnek (singleton). Süre widget'ın yoklama aralığından (5 sn) uzundur ki iki yoklama arasında kaybolmasın.</remarks>
public sealed class StorefrontTypingTracker : IStorefrontTypingTracker
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(8);
    /// <summary>Bu kadar kayıt birikince süresi geçenler temizlenir (mesaj yazmadan bırakılan sohbetler).</summary>
    private const int CleanupThreshold = 500;

    private readonly ConcurrentDictionary<Guid, DateTime> _operatorTypingUntil = new();

    /// <inheritdoc />
    public void MarkOperatorTyping(Guid sessionId)
    {
        var now = DateTime.UtcNow;
        _operatorTypingUntil[sessionId] = now + Lifetime;
        if (_operatorTypingUntil.Count < CleanupThreshold)
            return;

        foreach (var entry in _operatorTypingUntil)
        {
            if (entry.Value <= now)
                _operatorTypingUntil.TryRemove(entry);
        }
    }

    /// <inheritdoc />
    public void ClearOperatorTyping(Guid sessionId) => _operatorTypingUntil.TryRemove(sessionId, out _);

    /// <inheritdoc />
    public bool IsOperatorTyping(Guid sessionId)
        => _operatorTypingUntil.TryGetValue(sessionId, out var until) && until > DateTime.UtcNow;
}
