using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>AI Sohbet cevabını maille gönderir (cevabın altındaki "Mail ile gönder").</summary>
public interface IAiChatMailService
{
    /// <summary>
    /// Yalnız kullanıcının şirketindeki sohbetin AI cevabı gönderilir; metin istemciden alınmaz, mesajın kaydından okunur.
    /// Cevapta liste ya da rapor varsa bütün kayıtlarıyla Excel olarak eklenir.
    /// </summary>
    Task<AiChatMailResponse> SendAnswerAsync(Guid userId, SendAiChatAnswerMailRequest request, CancellationToken cancellationToken = default);
}
