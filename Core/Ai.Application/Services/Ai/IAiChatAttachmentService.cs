#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>AI Sohbet'te soruya eklenen dosyalar: yükleme, göndermeden silme ve soruya bağlama.</summary>
public interface IAiChatAttachmentService
{
    /// <summary>
    /// Dosyayı denetleyip saklar; soruya henüz bağlanmaz. Okunamayan, izin verilmeyen ya da çok büyük dosyada hata fırlatır.
    /// </summary>
    Task<AiChatAttachmentResponse> UploadAsync(Guid companyId, Guid userId, AiChatUploadFile file, CancellationToken cancellationToken = default);

    /// <summary>Henüz gönderilmemiş eki siler; gönderilmiş ek silinmez.</summary>
    Task DeletePendingAsync(Guid userId, Guid attachmentId, CancellationToken cancellationToken = default);

    /// <summary>Eklerin bu kullanıcının gönderilmemiş ekleri olduğunu denetler; değilse hata fırlatır.</summary>
    Task EnsurePendingAsync(Guid userId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default);

    /// <summary>Sohbetin dosyaları, soruların (mesaj kimliği) altında ve eklendiği sırayla.</summary>
    Task<IReadOnlyDictionary<Guid, List<AiChatAttachmentResponse>>> GetByConversationAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Ekleri kaydedilen soruya bağlar.</summary>
    Task LinkAsync(Guid userId, Guid conversationId, Guid messageId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default);
}
