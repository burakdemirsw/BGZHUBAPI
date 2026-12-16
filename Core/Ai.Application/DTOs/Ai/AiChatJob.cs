using System;

namespace Ai.Application.DTOs.Ai;

/// <summary>
/// Channel kuyruğuna yazılan AI chat işleme talebi.
/// BackgroundService tarafından debounce uygulanarak işlenir.
/// Kullanıcı mesajı kuyruğa yazılmadan önce DB'ye kaydedilmiş olmalıdır;
/// işleme sırasında yanıtlanmamış tüm kullanıcı mesajları geçmişten okunur.
/// </summary>
/// <param name="IsVoice">Son soru sesli sohbetten geldi (cevap sesli okunacak).</param>
public record AiChatJob(
    Guid ConversationId,
    Guid CompanyId,
    Guid? UserId,
    Guid UserMessageId,
    DateTime EnqueuedAt,
    string? Effort = null,
    bool IsVoice = false
);
