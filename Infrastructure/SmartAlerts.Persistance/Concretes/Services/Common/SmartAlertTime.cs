using System;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Türkiye saati dönüşümleri. Uygulama tabloları UTC tutar; bazı kanallar ve panelin gün filtreleri Türkiye saatiyle çalışır.</summary>
internal static class SmartAlertTime
{
    private static readonly TimeZoneInfo Turkey = ResolveTurkey();

    public static DateTime UtcToTurkey(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkey);

    public static DateTime TurkeyToUtc(DateTime turkeyLocal)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkeyLocal, DateTimeKind.Unspecified), Turkey);

    /// <summary>Türkiye saatine göre bugün.</summary>
    public static DateOnly Today()
        => DateOnly.FromDateTime(UtcToTurkey(DateTime.UtcNow));

    /// <summary>Türkiye saatine göre bugünün başlangıcı (UTC).</summary>
    public static DateTime TodayStartUtc()
        => TurkeyToUtc(UtcToTurkey(DateTime.UtcNow).Date);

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
