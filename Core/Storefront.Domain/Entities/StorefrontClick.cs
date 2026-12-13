using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontClicks — ziyaretçinin sitedeki sohbet düğmesine, bir yönlendirmeye, ürün düğmesine ya da "Powered by" bağlantısına tıklaması. Kişisel bilgi tutulmaz:
/// <see cref="VisitorId"/> tarayıcıda üretilen rastgele değerdir, yalnız kaç ayrı kişinin tıkladığını saymak içindir.
/// </summary>
public class StorefrontClick : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid VisitorId { get; set; }
    /// <summary>StorefrontCodes.ClickTypes: sohbeti açma, ürün düğmesi, "Powered by" bağlantısı ya da yönlendirmenin türü.</summary>
    public string ClickType { get; set; } = string.Empty;
    /// <summary>StorefrontCodes.ClickPlacements: düğmenin durduğu yer.</summary>
    public string Placement { get; set; } = string.Empty;
    /// <summary>Yönlendirmenin tıklandığı andaki yazısı; diğer tıklamalarda boş.</summary>
    public string? Label { get; set; }
    /// <summary>
    /// Yönlendirmede sayfanın adresi ya da hazır soru, ürün düğmesinde ürünün sitedeki numarası (ExternalProductId; ürün
    /// dizinde bulunamadıysa boş); sipariş takipte, sohbeti açmada ve "Powered by" bağlantısında boş.
    /// </summary>
    public string? Target { get; set; }
}
