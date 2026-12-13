using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontChatMessages — sohbet mesajı; asistan mesajında gösterilen kartlar, ziyaretçi mesajında yazarken baktığı
/// ürün (viewed_product) <see cref="CardsJson"/>'dadır.
/// Temsilcinin panelden yazdığı mesajda <see cref="SenderUserId"/> yazan kullanıcıdır.
/// </summary>
public class StorefrontChatMessage : BaseEntity
{
    public Guid SessionId { get; set; }
    public byte RoleCode { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? CardsJson { get; set; }
    public Guid? SenderUserId { get; set; }
    /// <summary>Ziyaretçi asistanın cevabını değerlendirdi: true yeterli, false yetersiz; değerlendirmediyse null.</summary>
    public bool? IsLiked { get; set; }
    /// <summary>
    /// Temsilcinin alıntılayarak cevap verdiği mesaj (aynı sohbetten). Alıntılanan mesaj sonradan silinebilir; o zaman alıntı
    /// "Mesaj silindi" görünür.
    /// </summary>
    public Guid? ReplyToMessageId { get; set; }

    /// <summary>Temsilcinin ziyaretçi mesajına bıraktığı emoji (StorefrontReactions); yoksa null.</summary>
    public string? OperatorReaction { get; set; }
    /// <summary>Ziyaretçinin cevaba bıraktığı emoji (StorefrontReactions); yoksa null.</summary>
    public string? VisitorReaction { get; set; }
    /// <summary>Temsilcinin mesajı son düzenlediği an; düzenlenmediyse null.</summary>
    public DateTime? EditedDate { get; set; }
    /// <summary>Panelde yıldızlandı (şirketteki herkes görür; ziyaretçi görmez).</summary>
    public bool IsStarred { get; set; }
    /// <summary>Başka bir sohbetten iletildi.</summary>
    public bool IsForwarded { get; set; }
    /// <summary>Cevabın ziyaretçinin tarayıcısına ulaştığı an. Bu bilgi tutulmadan önce yazılan mesajda null'dır.</summary>
    public DateTime? DeliveredDate { get; set; }
    /// <summary>Ziyaretçinin cevabı gördüğü an. Bu bilgi tutulmadan önce görülen mesajda null'dır.</summary>
    public DateTime? ReadDate { get; set; }

    public virtual StorefrontChatSession? Session { get; set; }
}
