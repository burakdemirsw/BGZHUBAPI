namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Sohbetten verilen siparişin kargo ücreti (TL, KDV dahil). Fee boş ya da 0 ise ücret alınmaz. FreeAbove: ürün toplamı (kupon
/// indirimi düşülmüş) bu tutar ve üzerindeyse kargo ücretsizdir; boşsa her siparişte ücret alınır. Ücret sipariş özetinde ayrı
/// satırdır ve siteye siparişin kargo tutarı olarak gider. Siteden okunmaz: mağaza sitesindeki ücreti buraya yazar.
/// </summary>
public record StorefrontShippingFeeSettings(decimal? Fee, decimal? FreeAbove);
