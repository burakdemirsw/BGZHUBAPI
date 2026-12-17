using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Storefront.Persistance.Concretes.Services.Delivery;

/// <summary>
/// Tahmini teslimin takvimi. İş günü hafta içidir; resmî bayramlar ve dinî bayramlar sayılmaz, arife (yarım gün) iş günüdür.
/// Dinî bayramlar Ümmü'l-Kura takviminden hesaplanır (Diyanet'in ilanıyla 2026-2027'de aynı, bir gün sapabilir); yıl başına elle
/// güncellenmez. Yeni özel gün <see cref="Occasions"/>'a eklenir.
/// </summary>
internal static class StorefrontDeliveryCalendar
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly UmAlQuraCalendar Hijri = new();
    private static readonly ConcurrentDictionary<int, HashSet<DateOnly>> HolidaysByYear = new();

    /// <summary>Resmî bayramlar (ay, gün).</summary>
    private static readonly (int Month, int Day)[] FixedHolidays = [(1, 1), (4, 23), (5, 1), (5, 19), (7, 15), (8, 30), (10, 29)];

    /// <summary>Dinî bayramlar: hicri ay, ilk gün ve gün sayısı (Ramazan Bayramı 1 Şevval, Kurban Bayramı 10 Zilhicce).</summary>
    private static readonly (int Month, int Day, int Length)[] ReligiousHolidays = [(10, 1, 3), (12, 10, 4)];

    /// <summary>Teslimin yetişip yetişmediği söylenen özel günler; tarihten en çok bu kadar gün önce söylenir.</summary>
    private const int OccasionWindowDays = 21;

    private static readonly (string Name, Func<int, DateOnly> Date)[] Occasions =
    [
        ("Yılbaşı", year => new DateOnly(year, 12, 31)),
        ("Sevgililer Günü", year => new DateOnly(year, 2, 14)),
        ("Anneler Günü", year => NthSunday(year, 5, 2)),
        ("Babalar Günü", year => NthSunday(year, 6, 3)),
    ];

    public static bool IsWorkday(DateOnly date)
        => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !HolidaysOf(date.Year).Contains(date);

    /// <summary>
    /// from'dan sonraki days'inci iş günü (cumartesi verilen siparişe 1 gün: pazartesi). days 0 ise from iş günüyse kendisi, değilse
    /// sonraki iş günü.
    /// </summary>
    public static DateOnly AddWorkdays(DateOnly from, int days)
    {
        var date = from;
        if (days <= 0)
        {
            while (!IsWorkday(date))
                date = date.AddDays(1);
            return date;
        }

        for (var i = 0; i < days; i++)
        {
            date = date.AddDays(1);
            while (!IsWorkday(date))
                date = date.AddDays(1);
        }
        return date;
    }

    /// <summary>
    /// Yaklaşan özel güne (21 gün içinde) en geç tarihle bile bir gün önceden yetişiyorsa söylenecek cümle ("Yılbaşı öncesi
    /// elinizde olur."); yetişmiyorsa ya da yakında özel gün yoksa null. Yetişmeyebileceği söylenmez: tarih zaten yazılıdır.
    /// </summary>
    public static string? OccasionNote(DateOnly today, DateOnly latest)
    {
        var next = Occasions
            .Select(o => (o.Name, Date: NextOccurrence(o.Date, today)))
            .Where(o => o.Date.DayNumber - today.DayNumber is > 0 and <= OccasionWindowDays)
            .OrderBy(o => o.Date)
            .FirstOrDefault();
        return next.Name is not null && latest < next.Date ? $"{next.Name} öncesi elinizde olur." : null;
    }

    /// <summary>"21 Aralık Pazartesi", "21-23 Aralık, Pazartesi-Çarşamba" ya da "30 Aralık - 4 Ocak, Çarşamba-Pazartesi".</summary>
    public static string RangeText(DateOnly earliest, DateOnly latest)
    {
        if (earliest == latest)
            return earliest.ToString("d MMMM dddd", Turkish);

        var days = $"{earliest.ToString("dddd", Turkish)}-{latest.ToString("dddd", Turkish)}";
        return earliest.Month == latest.Month
            ? $"{earliest.Day}-{latest.ToString("d MMMM", Turkish)}, {days}"
            : $"{earliest.ToString("d MMMM", Turkish)} - {latest.ToString("d MMMM", Turkish)}, {days}";
    }

    private static DateOnly NextOccurrence(Func<int, DateOnly> date, DateOnly today)
    {
        var thisYear = date(today.Year);
        return thisYear >= today ? thisYear : date(today.Year + 1);
    }

    private static DateOnly NthSunday(int year, int month, int nth)
    {
        var first = new DateOnly(year, month, 1);
        var firstSunday = first.AddDays(((int)DayOfWeek.Sunday - (int)first.DayOfWeek + 7) % 7);
        return firstSunday.AddDays(7 * (nth - 1));
    }

    private static HashSet<DateOnly> HolidaysOf(int year) => HolidaysByYear.GetOrAdd(year, static year =>
    {
        var days = FixedHolidays.Select(h => new DateOnly(year, h.Month, h.Day)).ToHashSet();
        // Gregoryen yıl iki hicri yıla yayılır.
        var firstHijriYear = Hijri.GetYear(new DateTime(year, 1, 1));
        foreach (var hijriYear in new[] { firstHijriYear, firstHijriYear + 1 })
        {
            foreach (var (month, day, length) in ReligiousHolidays)
            {
                var start = DateOnly.FromDateTime(Hijri.ToDateTime(hijriYear, month, day, 0, 0, 0, 0));
                for (var i = 0; i < length; i++)
                {
                    var holiday = start.AddDays(i);
                    if (holiday.Year == year)
                        days.Add(holiday);
                }
            }
        }
        return days;
    });
}
