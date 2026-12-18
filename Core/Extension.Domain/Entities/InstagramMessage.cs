using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// dbo.InstagramMessages — Instagram yazışmasının tek mesajı. Tekillik: (ConversationId, ExternalMessageId); Instagram aynı
/// bildirimi yeniden gönderirse ya da panelden giden cevap bildirimle geri gelirse ikinci kez yazılmaz.
/// </summary>
public class InstagramMessage : BaseEntity
{
    public Guid ConversationId { get; set; }

    /// <summary>Instagram'daki mesaj kimliği (mid).</summary>
    public string ExternalMessageId { get; set; } = string.Empty;

    /// <summary><see cref="InstagramCodes.MessageRoles"/></summary>
    public byte RoleCode { get; set; }

    /// <summary>Mesajın metni; yalnız eki olan mesajda boştur.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// İlk ekin türü (<see cref="InstagramCodes.AttachmentTypes"/>); eki yoksa null. Asistan buna bakar; bütün ekler
    /// <see cref="AttachmentsJson"/>'dadır.
    /// </summary>
    public string? AttachmentType { get; set; }

    /// <summary>İlk ekin adresi: indirildiyse kendi sunucumuzdaki, değilse Instagram'ın süreli adresi.</summary>
    public string? AttachmentUrl { get; set; }

    /// <summary>Mesajın bütün ekleri (<see cref="InstagramAttachment"/> listesi, JSON); eki yoksa null.</summary>
    public string? AttachmentsJson { get; set; }

    /// <summary>Kişi bu mesajla yazışmadaki başka bir mesajı yanıtladı (Instagram'daki kimliği).</summary>
    public string? ReplyToExternalMessageId { get; set; }

    /// <summary>Kişinin bu mesaja tepkisi (emoji); yoksa null.</summary>
    public string? Reaction { get; set; }

    /// <summary>Kişi mesajı gönderdikten sonra düzenledi; Text son hâlidir.</summary>
    public bool IsEdited { get; set; }

    /// <summary>Panelden cevap yazan kullanıcı.</summary>
    public Guid? SenderUserId { get; set; }

    /// <summary>Instagram'daki gönderilme zamanı (UTC).</summary>
    public DateTime SentDate { get; set; }

    public virtual InstagramConversation Conversation { get; set; } = null!;
}
