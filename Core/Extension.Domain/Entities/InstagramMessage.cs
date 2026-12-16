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

    /// <summary>İlk ekin türü (image, video, audio, file, share, story_mention, ig_reel…); eki yoksa null.</summary>
    public string? AttachmentType { get; set; }

    /// <summary>Ekin Instagram'daki adresi; Instagram bu adresleri bir süre sonra kapatır.</summary>
    public string? AttachmentUrl { get; set; }

    /// <summary>Panelden cevap yazan kullanıcı.</summary>
    public Guid? SenderUserId { get; set; }

    /// <summary>Instagram'daki gönderilme zamanı (UTC).</summary>
    public DateTime SentDate { get; set; }

    public virtual InstagramConversation Conversation { get; set; } = null!;
}
