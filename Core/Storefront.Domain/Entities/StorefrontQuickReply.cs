using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontQuickReplies — temsilcinin cevap alanında "/kısayol" ile eklediği hazır metin. Şirketin ortak listesidir.
/// </summary>
public class StorefrontQuickReply : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Başında "/" olmadan, küçük harf; şirkette benzersizdir.</summary>
    public string ShortCode { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}
