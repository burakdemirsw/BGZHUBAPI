using System;
using Domain.Entities.Common;

namespace Inbox.Domain.Entities;

/// <summary>
/// dbo.InboxMessages — konuşmanın mesajı. Kaynağı olan mesajın <see cref="BaseEntity.Id"/>'si kaynak kaydın kimliğidir (soru,
/// cevap, sohbet mesajı). Kaynakta silinen mesaj burada da silinir.
/// </summary>
public class InboxMessage : BaseEntity
{
    public Guid ConversationId { get; set; }
    public byte RoleCode { get; set; }
    /// <summary>Mesajı panelden yazan kullanıcı.</summary>
    public Guid? SenderUserId { get; set; }
    public string Content { get; set; } = string.Empty;
    /// <summary>Kartlar ve dosyalar: site sohbetinde site kartları, doğrudan mesajda ekler (InboxMediaPart listesi).</summary>
    public string? CardsJson { get; set; }
    /// <summary>Kişinin mesaja tepkisi (emoji); yoksa null.</summary>
    public string? Reaction { get; set; }
    /// <summary>Kişi mesajı gönderdikten sonra düzenledi.</summary>
    public bool IsEdited { get; set; }
    /// <summary>Alıntılanan mesaj; sonradan silinmiş olabilir.</summary>
    public Guid? ReplyToMessageId { get; set; }
    /// <summary>Mesajın kanaldaki kimliği; kanalın kendi kaydı varsa (pazaryeri, site) null.</summary>
    public string? ExternalMessageId { get; set; }
    /// <summary>Giden mesajın durumu; müşteri mesajında null.</summary>
    public byte? DeliveryStatus { get; set; }
    public string? ErrorMessage { get; set; }
    /// <summary>Müşteri AI cevabını değerlendirdi: true yeterli, false yetersiz.</summary>
    public bool? IsLiked { get; set; }
    /// <summary>Mesajın kanaldaki tarihi; sıralama buna göredir.</summary>
    public DateTime SentDate { get; set; }

    public virtual InboxConversation? Conversation { get; set; }
}
