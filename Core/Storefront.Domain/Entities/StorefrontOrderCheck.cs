using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontOrderChecks — sitede verilen siparişin sohbetlerle karşılaştırılma sırası (sitede sipariş numarası başına tek
/// satır). Sitenin bildiriminde telefon, ürün ve KDV'li tutar yoktur; arka plan işi siparişi siteden okuyup
/// <see cref="StorefrontAttributedOrder"/>'a bağlar ve satırı siler.
/// </summary>
public class StorefrontOrderCheck : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CompanyExtensionId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    /// <summary>Siparişin sitedeki iç numarası (Ticimax <c>ID</c>); bildirimde yoksa null.</summary>
    public string? ExternalOrderId { get; set; }
    /// <summary>Siparişi veren üyenin sitedeki numarası; misafir siparişinde null.</summary>
    public string? ExternalMemberId { get; set; }
    /// <summary>Okunamayan ya da ödemesi tamamlanmamış siparişe yeniden bakma sayısı.</summary>
    public int TryCount { get; set; }
    public DateTime NextCheckDate { get; set; }
    public string? ErrorMessage { get; set; }
}
