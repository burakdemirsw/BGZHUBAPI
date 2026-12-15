using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// AI chat hattındaki eşzamanlılığı sınırlar.
/// Üç seviye vardır: global sohbet slotu, global LLM çağrı slotu ve konuşma bazlı sıralama kilidi.
/// Tüm slotlar IDisposable döner; dispose edildiğinde slot serbest bırakılır.
/// </summary>
public interface IAiChatConcurrencyLimiter
{
    /// <summary>
    /// Bir sohbet turu için global işleme slotu alır.
    /// </summary>
    Task<IDisposable> AcquireChatSlotAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek bir LLM HTTP çağrısı için global slot alır.
    /// </summary>
    Task<IDisposable> AcquireLlmSlotAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Aynı konuşmanın turlarının birbirine karışmaması için konuşma bazlı kilit alır.
    /// </summary>
    Task<IDisposable> AcquireConversationLockAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Konuşmanın bir turu şu an bu sunucuda işleniyor ya da sırasını bekliyor.
    /// </summary>
    bool IsConversationBusy(Guid conversationId);
}
