using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.WhatsAppMessages — WhatsApp yazışmasının tek mesajı. Tekillik: (ConversationId, ExternalMessageId); WhatsApp aynı
/// bildirimi yeniden gönderirse ikinci kez yazılmaz.
/// </summary>
public class WhatsAppMessage : BaseEntity
{
    public Guid ConversationId { get; set; }

    /// <summary>WhatsApp'taki mesaj kimliği (wamid).</summary>
    public string ExternalMessageId { get; set; } = string.Empty;

    /// <summary><see cref="WhatsAppCodes.MessageRoles"/></summary>
    public byte RoleCode { get; set; }

    /// <summary>Mesajın metni (ekin açıklaması dahil); yalnız eki olan mesajda boştur.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// İlk ekin türü (<see cref="WhatsAppCodes.AttachmentTypes"/>); eki yoksa null. Asistan buna bakar; bütün ekler
    /// <see cref="AttachmentsJson"/>'dadır.
    /// </summary>
    public string? AttachmentType { get; set; }

    /// <summary>İlk ekin adresi (kendi sunucumuzda); indirilemediyse null.</summary>
    public string? AttachmentUrl { get; set; }

    /// <summary>Mesajın bütün ekleri (<see cref="WhatsAppAttachment"/> listesi, JSON); eki yoksa null.</summary>
    public string? AttachmentsJson { get; set; }

    /// <summary>Kişi bu mesajla yazışmadaki başka bir mesajı yanıtladı (WhatsApp'taki kimliği).</summary>
    public string? ReplyToExternalMessageId { get; set; }

    /// <summary>Kişinin bu mesaja tepkisi (emoji); yoksa null.</summary>
    public string? Reaction { get; set; }

    /// <summary>Giden mesaj kişiye ulaşmadı (WhatsApp'ın "failed" bildirimi); nedeni WhatsApp'ın açıklamasıdır.</summary>
    public string? FailureReason { get; set; }

    /// <summary>Panelden cevap yazan kullanıcı.</summary>
    public Guid? SenderUserId { get; set; }

    /// <summary>WhatsApp'taki gönderilme zamanı (UTC).</summary>
    public DateTime SentDate { get; set; }

    public virtual WhatsAppConversation Conversation { get; set; } = null!;
}
