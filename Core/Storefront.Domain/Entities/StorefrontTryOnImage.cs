using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontTryOnImages — ziyaretçinin istediği tahmini görsel (ürünün kendisinde nasıl duracağı). Mağazanın günlük sınırı bu
/// kayıtlardan sayılır (oluşturulamayanlar sayılmaz). Ziyaretçinin boyu, kilosu ve vücut tipi burada saklanmaz; görsel kartıyla
/// sohbet geçmişinde kalır.
/// </summary>
public class StorefrontTryOnImage : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WidgetId { get; set; }
    public Guid SessionId { get; set; }
    /// <summary>Ürünün sitedeki numarası.</summary>
    public string ExternalProductId { get; set; } = string.Empty;
    /// <summary><see cref="Constants.StorefrontCodes.TryOnStatuses"/></summary>
    public byte StatusCode { get; set; }
    /// <summary>Hazırlanan görselin adresi; hazır değilse boş.</summary>
    public string? ImageUrl { get; set; }
    public DateTime? CompletedDate { get; set; }
}
