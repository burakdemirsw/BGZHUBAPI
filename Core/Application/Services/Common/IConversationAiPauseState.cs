#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// Konuşmada AI'nın durdurulup durdurulmadığı (Sohbetler'deki "AI'ya devret" düğmesi). Durumu kendisi tutmayan kanalda (Instagram)
/// Sohbetler'in satırında durur; Inbox katmanı uygular, kanal ve asistan katmanları Inbox'a bağımlı olmadan bu arayüzü kullanır.
/// </summary>
public interface IConversationAiPauseState
{
    /// <summary>Konuşmada AI durdurulmuş mu; konuşma Sohbetler'e henüz aktarılmadıysa false.</summary>
    Task<bool> IsPausedAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// AI'yı konuşmada durdurur (temsilci yazdı ya da müşteri yetkili istedi) ve açık ekranlara haber verir. Konuşma Sohbetler'e
    /// henüz aktarılmadıysa ya da zaten durdurulmuşsa bir şey yapmaz; değiştiyse true döner.
    /// </summary>
    Task<bool> PauseAsync(Guid conversationId, CancellationToken cancellationToken = default);
}
