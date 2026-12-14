using System;

namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Kurala bağlı kupon: mağazanın kendi sitesinde açtığı kuponu asistanın kime vereceği. MinCartTotal: sohbetteki sepet bu tutara
/// ulaşınca verilir (boşsa sepet kuralı yok). IsForUndecided: ürünlere baktığı hâlde karar veremeyen ziyaretçiye verilir.
/// DiscountType (percent / amount) yalnız site indirimin yüzde mi tutar mı olduğunu yazmıyorsa kullanılır.
/// </summary>
public sealed record StorefrontCouponSetting(
    bool IsEnabled,
    string? Code,
    string? DiscountType,
    decimal? MinCartTotal,
    bool IsForUndecided);

/// <summary>
/// Kuponun sitedeki hâli. DiscountValue sitenin yazdığı metindir ("%10", "250,00 TL"). Tarihler Türkiye saatidir; sınırı
/// olmayan alan null'dır. RemainingUse: kalan kullanım hakkı, kupon sınırsızsa null.
/// </summary>
public sealed record StorefrontSiteCoupon(
    string Code,
    string? DiscountValue,
    decimal MinOrderAmount,
    DateTime? StartDate,
    DateTime? EndDate,
    int? RemainingUse,
    bool IsActive);

/// <summary>Panel: kuponun sitedeki durumu. DiscountType site türü yazmıyorsa firmanın seçimidir.</summary>
public sealed record StorefrontCouponStatusRequest(Guid CompanyExtensionId, string? Code, string? DiscountType = null);

/// <summary>
/// DiscountText: "%10 indirim"; türü bilinmiyorsa null. IsDiscountTypeKnown: site yüzde / tutar bilgisini yazıyor. Problem:
/// kuponun neden verilemeyeceği, sorun yoksa null.
/// </summary>
public sealed record StorefrontCouponStatusResponse(
    string Code,
    string? DiscountText,
    bool IsDiscountTypeKnown,
    decimal MinOrderAmount,
    DateTime? EndDate,
    int? RemainingUse,
    string? Problem,
    StorefrontCouponUsageResponse Usage);

/// <summary>Son 30 gün: kaç sohbette verildiği, kaç sohbet siparişinde kullanıldığı ve toplam indirim. Siteden verilen siparişler sayılmaz.</summary>
public sealed record StorefrontCouponUsageResponse(int OfferedCount, int OrderCount, decimal DiscountTotal);
