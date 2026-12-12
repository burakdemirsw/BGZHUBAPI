using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services
{
    /// <summary>
    /// Üretilen cevapların bellekteki bekleme kuyruğu: cevap ekranda açıksa istemci onu görüldü işaretler, kısa süre içinde
    /// işaretlenmeyen cevabın bildirimi gönderilir. Kalıcı değildir: API yeniden başlarken bekleyen bildirim kaybolabilir.
    /// </summary>
    public interface IAiChatAnswerPushQueue
    {
        void Enqueue(AiChatAnswerPush answer);
    }

    /// <summary>AI Sohbet'in telefon bildirimleri. Hata dışarı taşınmaz (yalnız loglanır).</summary>
    public interface IAiChatPushNotifier
    {
        /// <summary>Cevap hâlâ görülmediyse soruyu soran kullanıcıya bildirim yayınlar.</summary>
        Task NotifyAnswerIfUnseenAsync(AiChatAnswerPush answer, CancellationToken cancellationToken = default);
    }
}
