using System.Globalization;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Sohbetten verilen siparişin kargo ücreti: kayıt, denetim, hesap ve asistana verilen metin. Ücretsiz kargo sınırı ürün
/// toplamına göredir, kupon indirimi düşülmüş tutara bakılır (ücretlerin kendisi hesaba girmez). Ücret siteden okunmaz,
/// mağaza Ayarlar'dan girer.
/// </summary>
internal static class StorefrontShippingFeeRules
{
    private const decimal MaxFee = 100_000m;
    private const decimal MaxAmount = 10_000_000m;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static StorefrontShippingFeeSettings ToSettings(StorefrontWidget widget)
        => new(widget.ShippingFee, widget.FreeShippingMinTotal);

    /// <summary>Panelden gelen ayarı denetleyip widget'a yazar (kaydetmez). 0 ücret "ücret alınmaz" demektir, boş saklanır.</summary>
    public static void Apply(StorefrontWidget widget, StorefrontShippingFeeSettings settings)
    {
        if (settings.Fee is { } fee && !IsAmount(fee, MaxFee, allowZero: true))
            throw StorefrontErrors.ShippingFeeInvalid($"0 ile {Amount(MaxFee)} TL arasında, en fazla iki ondalıklı bir tutar olmalıdır.");
        if (settings.FreeAbove is { } freeAbove && !IsAmount(freeAbove, MaxAmount, allowZero: false))
            throw StorefrontErrors.ShippingFeeInvalid("ücretsiz kargo sınırı 0'dan büyük, en fazla iki ondalıklı bir tutar olmalıdır.");

        widget.ShippingFee = settings.Fee is > 0 ? settings.Fee : null;
        widget.FreeShippingMinTotal = settings.FreeAbove;
    }

    /// <summary>Siparişe eklenecek kargo ücreti; ürün toplamı (indirim düşülmüş) ücretsiz kargo sınırındaysa 0.</summary>
    public static decimal GetFee(StorefrontWidget widget, decimal discountedProductTotal)
    {
        if (widget.ShippingFee is not { } fee || fee <= 0)
            return 0m;
        return widget.FreeShippingMinTotal is { } freeAbove && discountedProductTotal >= freeAbove ? 0m : fee;
    }

    /// <summary>Asistana: "85 TL; ürün toplamı 1.500 TL ve üzerindeyse ücretsiz." Ücret yoksa null.</summary>
    public static string? Describe(StorefrontWidget widget)
    {
        if (widget.ShippingFee is not > 0)
            return null;
        var fee = $"{Amount(widget.ShippingFee.Value)} TL";
        return widget.FreeShippingMinTotal is { } freeAbove
            ? $"{fee}; ürün toplamı (indirimden sonra) {Amount(freeAbove)} TL ve üzerindeyse kargo ücretsiz."
            : $"{fee}, her siparişte.";
    }

    /// <summary>"1.885" ya da kuruşluysa "1.885,50".</summary>
    private static string Amount(decimal value) => value.ToString(value == decimal.Truncate(value) ? "N0" : "N2", Turkish);

    private static bool IsAmount(decimal value, decimal max, bool allowZero)
        => (allowZero ? value >= 0 : value > 0) && value <= max && decimal.Round(value, 2) == value;
}
