#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Domain.Entities;

namespace Ai.Application.Services;

/// <summary>AI Sohbet'in dosyaları: soruya eklenenler ve AI'nın hazırladıkları.</summary>
public interface IAiChatAttachmentService
{
    /// <summary>
    /// Dosyayı denetleyip saklar; soruya henüz bağlanmaz. Okunamayan, izin verilmeyen ya da çok büyük dosyada hata fırlatır.
    /// </summary>
    Task<AiChatAttachmentResponse> UploadAsync(Guid companyId, Guid userId, AiChatUploadFile file, CancellationToken cancellationToken = default);

    /// <summary>
    /// AI'nın hazırladığı dosyayı saklar; cevaba <see cref="LinkAsync"/> ile bağlanır, bağlanmazsa gönderilmemiş ek gibi silinir.
    /// Excel, CSV, Word, PDF ve metin dışındaki dosyada hata fırlatır.
    /// </summary>
    Task<AiChatAttachment> AddPreparedAsync(Guid companyId, Guid userId, string fileName, byte[] content, CancellationToken cancellationToken = default);

    /// <summary>Sohbete eklenmiş ya da AI'nın hazırladığı dosyanın içeriği; şirketin böyle bir dosyası yoksa hata fırlatır.</summary>
    Task<AiChatAttachmentFile> DownloadAsync(Guid companyId, Guid attachmentId, CancellationToken cancellationToken = default);

    /// <summary>Mesajın dosyaları, eklendiği sırayla; okunamayan dosya atlanır.</summary>
    Task<List<AiChatAttachmentFile>> GetFilesAsync(Guid companyId, Guid messageId, CancellationToken cancellationToken = default);

    /// <summary>Henüz gönderilmemiş eki siler; gönderilmiş ek silinmez.</summary>
    Task DeletePendingAsync(Guid userId, Guid attachmentId, CancellationToken cancellationToken = default);

    /// <summary>Eklerin bu kullanıcının gönderilmemiş ekleri olduğunu denetler; değilse hata fırlatır.</summary>
    Task EnsurePendingAsync(Guid userId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default);

    /// <summary>Sohbetin dosyaları, soruların (mesaj kimliği) altında ve eklendiği sırayla.</summary>
    Task<IReadOnlyDictionary<Guid, List<AiChatAttachmentResponse>>> GetByConversationAsync(Guid conversationId, CancellationToken cancellationToken = default);

    /// <summary>Ekleri kaydedilen mesaja (soruya ya da AI'nın cevabına) bağlar.</summary>
    Task LinkAsync(Guid userId, Guid conversationId, Guid messageId, IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default);
}
