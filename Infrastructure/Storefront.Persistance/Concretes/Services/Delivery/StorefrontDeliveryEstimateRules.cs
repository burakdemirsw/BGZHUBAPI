using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Geography;

namespace Storefront.Persistance.Concretes.Services.Delivery;

/// <summary>
/// "Ne Zaman Gelir?" ayarı (StorefrontWidgets.DeliveryEstimateJson): okuma, doğrulama ve tarih hesabı. Süreler iş günüdür
/// (<see cref="StorefrontDeliveryCalendar"/>).
/// </summary>
public static class StorefrontDeliveryEstimateRules
{
    public const int MaxDays = 30;

    /// <summary>Hiç kaydedilmemiş ayar: kapalı, sık görülen süreler.</summary>
    public static readonly StorefrontDeliveryEstimateSettings Defaults = new(
        IsEnabled: false, OriginCity: null,
        DispatchMinDays: 1, DispatchMaxDays: 3,
        SameCityMinDays: 1, SameCityMaxDays: 2,
        OtherCityMinDays: 2, OtherCityMaxDays: 4);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Kayıtlı ayar; kaydı yoksa ya da okunamıyorsa varsayılan (kapalı).</summary>
    public static StorefrontDeliveryEstimateSettings GetSettings(StorefrontWidget widget)
    {
        if (string.IsNullOrWhiteSpace(widget.DeliveryEstimateJson))
            return Defaults;

        try
        {
            return JsonSerializer.Deserialize<StorefrontDeliveryEstimateSettings>(widget.DeliveryEstimateJson, Json) ?? Defaults;
        }
        catch (JsonException)
        {
            return Defaults;
        }
    }

    /// <summary>Araç açık ve gönderilen il biliniyor; sohbette sorulabilir.</summary>
    public static bool IsUsable(StorefrontWidget widget) => IsUsable(GetSettings(widget));

    /// <summary>Ürün sayfasındaki düğme ili sormadan önce ad soyad ve telefon ister (kaydında yoksa açık).</summary>
    public static bool IsContactRequired(StorefrontWidget widget) => GetSettings(widget).IsContactRequired;

    /// <summary>Araç kullanılabilir ve ürün sayfasındaki düğmede de dönmesi istenmiş.</summary>
    public static bool ShowsPageButton(StorefrontWidget widget)
        => GetSettings(widget) is { IsPageButtonEnabled: true } settings && IsUsable(settings);

    private static bool IsUsable(StorefrontDeliveryEstimateSettings settings)
        => settings.IsEnabled && StorefrontProvinces.Find(settings.OriginCity) is not null;

    /// <summary>Ayarı doğrulayıp yazar; il listedeki yazımıyla saklanır. Açıkken il zorunludur.</summary>
    public static void Apply(StorefrontWidget widget, StorefrontDeliveryEstimateSettings settings)
    {
        var city = string.IsNullOrWhiteSpace(settings.OriginCity) ? null : StorefrontProvinces.Find(settings.OriginCity)?.Name;
        if (city is null && (settings.IsEnabled || !string.IsNullOrWhiteSpace(settings.OriginCity)))
            throw StorefrontErrors.DeliveryEstimateSettingsInvalid("Ürünlerin gönderildiği ili listeden seçin.");

        EnsureRange("Kargoya verilme süresi", settings.DispatchMinDays, settings.DispatchMaxDays);
        EnsureRange("Aynı ilde teslim süresi", settings.SameCityMinDays, settings.SameCityMaxDays);
        EnsureRange("Öteki illerde teslim süresi", settings.OtherCityMinDays, settings.OtherCityMaxDays);

        widget.DeliveryEstimateJson = JsonSerializer.Serialize(settings with { OriginCity = city }, Json);
    }

    /// <summary>
    /// Bugün verilen siparişin seçilen ile en erken ve en geç teslim günü: kargoya verilme süresinin ucuna, il gönderilen ille
    /// aynıysa aynı ildeki, değilse öteki illerdeki teslim süresi eklenir.
    /// </summary>
    public static (DateOnly Earliest, DateOnly Latest) Estimate(StorefrontDeliveryEstimateSettings settings, string city, DateOnly today)
    {
        var isSameCity = StorefrontProvinces.Find(settings.OriginCity)?.Name == StorefrontProvinces.Find(city)?.Name;
        var (transitMin, transitMax) = isSameCity
            ? (settings.SameCityMinDays, settings.SameCityMaxDays)
            : (settings.OtherCityMinDays, settings.OtherCityMaxDays);

        var earliest = StorefrontDeliveryCalendar.AddWorkdays(StorefrontDeliveryCalendar.AddWorkdays(today, settings.DispatchMinDays), transitMin);
        var latest = StorefrontDeliveryCalendar.AddWorkdays(StorefrontDeliveryCalendar.AddWorkdays(today, settings.DispatchMaxDays), transitMax);
        return (earliest, latest);
    }

    private static void EnsureRange(string name, int min, int max)
    {
        if (min < 0 || max > MaxDays || min > max)
            throw StorefrontErrors.DeliveryEstimateSettingsInvalid($"{name} 0 ile {MaxDays} iş günü arasında olmalı; en az, en çoktan büyük olamaz.");
    }
}
