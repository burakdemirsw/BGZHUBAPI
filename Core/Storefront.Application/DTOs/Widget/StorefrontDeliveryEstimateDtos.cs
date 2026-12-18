namespace Storefront.Application.DTOs.Widget;

/// <summary>
/// "Ne Zaman Gelir?" ve tahmini teslim süreleri. IsEnabled: müşteri sohbette sorunca asistan tarihi hesaplar
/// (estimate_delivery_date). IsPageButtonEnabled: ürün sayfasında "Ne Zaman Gelir?" düğmesi de çıkar; kaydında yoksa (eski kayıt)
/// açık sayılır. IsInChat: düğme müşteriyi sohbete aktarır; kapalıysa il ve tarih ürün sayfasındaki pencerededir
/// (storefront-chat/delivery-estimate), sohbete bir şey yazılmaz. Kaydında yoksa açık sayılır. IsContactRequired: düğme ili sormadan
/// önce ad soyad ve telefon ister (iki yolda da); kaydında yoksa açık sayılır. OriginCity: ürünlerin gönderildiği il (il listesindeki yazımıyla). Süreler iş günüdür (hafta içi, resmî ve dinî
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
    bool IsPageButtonEnabled = true,
    bool IsInChat = true,
    bool IsContactRequired = true);
