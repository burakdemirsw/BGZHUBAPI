namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// Ürün sayfasındaki "Ne Zaman Gelir?" ve tahmini teslim süreleri. IsEnabled: araç düğmede döner. OriginCity: ürünlerin
/// gönderildiği il (il listesindeki yazımıyla). Süreler iş günüdür (hafta içi, resmî ve dinî bayramlar sayılmaz): Dispatch
/// siparişten kargoya verilmeye, SameCity gönderilen ilin içinde, OtherCity öteki illerde kargoya verilmeden teslime kadar.
/// Siteden okunmaz: mağaza kendi sürelerini yazar. Müşteriye en erken ve en geç tarih gösterilir.
/// </summary>
public record StorefrontDeliveryEstimateSettings(
    bool IsEnabled,
    string? OriginCity,
    int DispatchMinDays,
    int DispatchMaxDays,
    int SameCityMinDays,
    int SameCityMaxDays,
    int OtherCityMinDays,
    int OtherCityMaxDays);
