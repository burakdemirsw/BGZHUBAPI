namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// "Ne Zaman Gelir?" ve tahmini teslim süreleri. IsEnabled: müşteri sohbette sorunca asistan tarihi hesaplar
/// (estimate_delivery_date). IsPageButtonEnabled: araç ürün sayfasındaki düğmede de döner; kaydında yoksa (eski kayıt) açık
/// sayılır. OriginCity: ürünlerin gönderildiği il (il listesindeki yazımıyla). Süreler iş günüdür (hafta içi, resmî ve dinî
/// bayramlar sayılmaz): Dispatch siparişten kargoya verilmeye, SameCity gönderilen ilin içinde, OtherCity öteki illerde kargoya
/// verilmeden teslime kadar. Siteden okunmaz: mağaza kendi sürelerini yazar. Müşteriye en erken ve en geç tarih gösterilir.
/// </summary>
public record StorefrontDeliveryEstimateSettings(
    bool IsEnabled,
    string? OriginCity,
    int DispatchMinDays,
    int DispatchMaxDays,
    int SameCityMinDays,
    int SameCityMaxDays,
    int OtherCityMinDays,
    int OtherCityMaxDays,
    bool IsPageButtonEnabled = true);
