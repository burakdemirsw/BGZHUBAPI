#nullable enable
using System;
using System.Globalization;
using System.Security.Cryptography;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>ikas ve Shopify kuponlarının ortak işleri: kod üretme ve Türkiye günü sınırları.</summary>
internal static class CustomerCouponText
{
    /// <summary>Karıştırılabilen harf ve rakamlar (0 / O, 1 / I) kullanılmaz; kodu müşteri elle yazabilir.</summary>
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 8;

    private static readonly TimeZoneInfo Turkey = ResolveTurkey();

    public static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    public static string NewCode(string prefix) => $"{prefix}{RandomNumberGenerator.GetString(CodeAlphabet, CodeLength)}";

    /// <summary>Türkiye günü <paramref name="day"/>'in son saniyesi.</summary>
    public static DateTimeOffset EndOfTurkeyDay(DateOnly day)
    {
        var local = day.ToDateTime(new TimeOnly(23, 59, 59));
        return new DateTimeOffset(local, Turkey.GetUtcOffset(local));
    }

    /// <summary>"%10" ya da "100 TL".</summary>
    public static string DiscountText(bool isPercent, decimal value)
        => isPercent ? "%" + value.ToString("0.##", TurkishCulture) : value.ToString("#,##0.##", TurkishCulture) + " TL";

    private static TimeZoneInfo ResolveTurkey()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
    }
}
