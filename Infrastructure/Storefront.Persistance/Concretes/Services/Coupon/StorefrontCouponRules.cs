using System;
using System.Globalization;
using System.Linq;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Coupon;

/// <summary>Kuponun indirimi: türü ve değeri (yüzde 0-100 arası, tutar TL).</summary>
internal sealed record StorefrontCouponValue(string Type, decimal Value)
{
    public bool IsPercent => Type == StorefrontCodes.CouponDiscountTypes.Percent;

    /// <summary>"%10 indirim" ya da "50 TL indirim".</summary>
    public string Text => $"{(IsPercent ? $"%{StorefrontCouponRules.NumberText(Value)}" : $"{StorefrontCouponRules.NumberText(Value)} TL")} indirim";
}

/// <summary>Siteden okunan kuponun çözülmesi: indirimi, geçerliliği ve sepetteki karşılığı.</summary>
internal static class StorefrontCouponRules
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Site indirimin yüzde mi tutar mı olduğunu yazmış mı.</summary>
    public static bool HasDiscountType(string? discountValue) => ReadType(discountValue) is not null;

    /// <summary>
    /// Sitenin yazdığı indirim ("%10", "10%", "250,00 TL"). Yalnız sayı yazıyorsa türü firmanın seçimidir; tahmin edilmez.
    /// Türü bilinmeyen, sıfır ya da %100 ve üzeri indirim null döner.
    /// </summary>
    public static StorefrontCouponValue? ReadValue(string? discountValue, string? fallbackType)
    {
        var type = ReadType(discountValue) ?? fallbackType;
        if (type is null || ReadNumber(discountValue) is not { } value || value <= 0)
            return null;

        return type == StorefrontCodes.CouponDiscountTypes.Percent && value >= 100 ? null : new StorefrontCouponValue(type, value);
    }

    /// <summary>Metindeki sayı: "1.250,00 TL", "1,250.00", "10.5", "250". Üç haneli tek ayraç binlik sayılır.</summary>
    public static decimal? ReadNumber(string? value)
    {
        var text = new string((value ?? string.Empty).Where(c => char.IsAsciiDigit(c) || c is ',' or '.').ToArray()).Trim(',', '.');
        if (text.Length == 0)
            return null;

        var last = text.LastIndexOfAny([',', '.']);
        if (last >= 0)
        {
            var separator = text[last];
            var other = separator == ',' ? '.' : ',';
            var isDecimal = text.Contains(other) || (text.Count(c => c == separator) == 1 && text.Length - last - 1 != 3);
            text = isDecimal
                ? $"{Digits(text[..last])}.{text[(last + 1)..]}"
                : Digits(text);
        }

        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>Kupon neden kullanılamıyor; kullanılabiliyorsa null.</summary>
    public static string? FindProblem(StorefrontSiteCoupon coupon, DateTime utcNow)
    {
        var now = StorefrontWorkingHours.ToTurkeyTime(utcNow);
        if (!coupon.IsActive)
            return "Kupon web sitesinde kapalı.";
        if (coupon.StartDate is { } start && start > now)
            return $"Kupon henüz başlamadı; başlangıcı {start.ToString("d MMMM yyyy", Turkish)}.";
        if (EndOf(coupon.EndDate) < now)
            return "Kuponun süresi doldu.";
        return coupon.RemainingUse == 0 ? "Kuponun kullanım hakkı bitti." : null;
    }

    /// <summary>Sepetteki indirim tutarı; tutar kuponu sepetten büyük ya da eşitse 0 (bedava sipariş verilmez).</summary>
    public static decimal GetAmount(StorefrontCouponValue value, decimal productTotal)
    {
        var amount = value.IsPercent
            ? Math.Round(productTotal * value.Value / 100, 2, MidpointRounding.AwayFromZero)
            : value.Value;
        return amount < productTotal ? amount : 0m;
    }

    /// <summary>"1.250" ya da kuruşluysa "1.250,50".</summary>
    public static string NumberText(decimal value) => value.ToString(value == decimal.Truncate(value) ? "N0" : "N2", Turkish);

    /// <summary>Saati yazılmamış bitiş gününün sonuna kadar geçerlidir.</summary>
    private static DateTime? EndOf(DateTime? date) => date is { } end && end.TimeOfDay == TimeSpan.Zero ? end.AddDays(1) : date;

    private static string? ReadType(string? discountValue)
    {
        if (string.IsNullOrWhiteSpace(discountValue))
            return null;
        if (discountValue.Contains('%'))
            return StorefrontCodes.CouponDiscountTypes.Percent;
        return discountValue.Contains("TL", StringComparison.OrdinalIgnoreCase) || discountValue.Contains("TRY", StringComparison.OrdinalIgnoreCase) || discountValue.Contains('₺')
            ? StorefrontCodes.CouponDiscountTypes.Amount
            : null;
    }

    private static string Digits(string text) => new(text.Where(char.IsAsciiDigit).ToArray());
}
