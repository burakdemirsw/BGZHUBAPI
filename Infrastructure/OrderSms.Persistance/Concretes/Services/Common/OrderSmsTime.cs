using System;
using OrderSms.Application.DTOs;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>
/// Türkiye saati dönüşümleri. Uygulama tabloları UTC tutar; e-ticaret sitesi (Ticimax) ve panelin gün filtreleri Türkiye
/// saatiyle çalışır.
/// </summary>
internal static class OrderSmsTime
{
    private static readonly TimeZoneInfo Turkey = ResolveTurkey();

    public static DateTime UtcToTurkey(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkey);

    public static DateTime TurkeyToUtc(DateTime turkeyLocal)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkeyLocal, DateTimeKind.Unspecified), Turkey);

    /// <summary>Türkiye saatinin UTC farkı (dakika). Türkiye 2016'dan beri yaz saati uygulamaz; fark sabit +180'dir.</summary>
    public static int OffsetMinutes()
        => (int)Turkey.GetUtcOffset(DateTime.UtcNow).TotalMinutes;

    /// <summary>Türkiye saatine göre bugünün başlangıcı (UTC).</summary>
    public static DateTime TodayStartUtc()
        => TurkeyToUtc(UtcToTurkey(DateTime.UtcNow).Date);

    /// <summary>Şu an sessiz saatteyse biteceği an (UTC); değilse ya da sessiz saat yoksa null.</summary>
    public static DateTime? QuietEndUtc(OrderSmsQuietHours? quietHours)
        => quietHours?.EndAfter(UtcToTurkey(DateTime.UtcNow)) is { } end ? TurkeyToUtc(end) : null;

    private static TimeZoneInfo ResolveTurkey()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            // ICU'suz Windows'ta IANA kimliği bulunamazsa Windows kimliği kullanılır.
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
    }
}
