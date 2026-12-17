using System;
using CartReminder.Application.DTOs;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>
/// Türkiye saati dönüşümleri. Uygulama tabloları UTC tutar; e-ticaret sitesi (Ticimax), gönderim saatleri ve panelin gün filtreleri
/// Türkiye saatiyle çalışır.
/// </summary>
internal static class CartReminderTime
{
    private static readonly TimeZoneInfo Turkey = ResolveTurkey();

    public static DateTime UtcToTurkey(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Turkey);

    public static DateTime TurkeyToUtc(DateTime turkeyLocal)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkeyLocal, DateTimeKind.Unspecified), Turkey);

    /// <summary>Türkiye saatine göre bugünün başlangıcı (UTC).</summary>
    public static DateTime TodayStartUtc()
        => TurkeyToUtc(UtcToTurkey(DateTime.UtcNow).Date);

    /// <summary>Türkiye'de bugün.</summary>
    public static DateOnly Today()
        => DateOnly.FromDateTime(UtcToTurkey(DateTime.UtcNow));

    /// <summary>Verilen andan sonra SMS gönderilebilecek ilk an (UTC); saat aralığı içindeyse kendisi.</summary>
    public static DateTime NextSendUtc(CartReminderSendHours hours, DateTime utc)
        => TurkeyToUtc(hours.NextOpening(UtcToTurkey(utc)));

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
