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

    public virtual StorefrontChatSession? Session { get; set; }
}
