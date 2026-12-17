using System;
using System.Linq;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Panel listelerinin araması. Digits: aramadaki rakamlar ("0532 123 45 67" yazılınca kayıtlı numarayla eşleşsin);
/// yeterli rakam yoksa null.
/// </summary>
internal sealed record StorefrontPanelSearch(string Term, string? Digits)
{
    private const int MaxLength = 100;
    /// <summary>Telefonla aramada en az bu kadar rakam girilmişse rakamlar ayrıca aranır.</summary>
    private const int MinPhoneDigits = 4;

    /// <summary>Arama boşsa null.</summary>
    public static StorefrontPanelSearch? Parse(string? search)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term))
            return null;
        if (term.Length > MaxLength)
            term = term[..MaxLength];

        var digits = new string(term.Where(char.IsDigit).ToArray()).TrimStart('0');
        return new StorefrontPanelSearch(term, digits.Length >= MinPhoneDigits ? digits : null);
    }
}

/// <summary>Seçilen Türkiye günlerinin UTC aralığı: From dahil, To hariç (bitiş günü aralığın içindedir).</summary>
internal sealed record StorefrontPanelPeriod(DateTime? From, DateTime? To)
{
    private const string TurkeyTimeZoneId = "Europe/Istanbul";

    public static StorefrontPanelPeriod Create(DateTime? startDate, DateTime? endDate)
        => new(
            startDate is { } start ? DayStartUtc(start) : null,
            endDate is { } end ? DayStartUtc(end).AddDays(1) : null);

    /// <summary>Bugünle birlikte son <paramref name="days"/> Türkiye günü; bitişi açıktır.</summary>
    public static StorefrontPanelPeriod LastDays(int days, DateTime utcNow) => Create(Today(utcNow).AddDays(1 - days), null);

    /// <summary>Türkiye'deki bugün.</summary>
    public static DateTime Today(DateTime utcNow)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId)).Date;

    /// <summary>Türkiye saatinin UTC farkı (dakika); kayıtları veritabanında Türkiye gününe göre gruplamak için.</summary>
    public static int OffsetMinutes(DateTime utcNow)
        => (int)TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId).GetUtcOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc)).TotalMinutes;

    /// <summary>Türkiye saatiyle gelen zamanın (ör. e-ticaret sitesinin verdiği) UTC karşılığı.</summary>
    public static DateTime TurkeyToUtc(DateTime turkeyTime)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkeyTime, DateTimeKind.Unspecified), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));

    private static DateTime DayStartUtc(DateTime day) => TurkeyToUtc(day.Date);
}
