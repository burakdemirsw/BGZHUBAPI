using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Müşteri temsilcisi mesai saatleri (Türkiye saati). Ayarın saklanışı, şu an açık mı, bir sonraki mesai ve ziyaretçiye
/// giden metinler tek yerdedir; AI talimatı ve mesai dışı mesajı aynı kuralları kullanır. Sohbetin sitede göründüğü
/// saatler de bu günlerden hesaplanır (<see cref="GetVisibility"/>).
/// </summary>
internal sealed class StorefrontWorkingHours
{
    public const int MaxMessageLength = 300;

    private const string TimeFormat = "HH:mm";
    private const string TurkeyTimeZoneId = "Europe/Istanbul";
    private const int DaysInWeek = 7;
    private static readonly TimeOnly EndOfDay = new(23, 59);
    private static readonly TimeOnly DefaultReportOpen = new(9, 0);
    private static readonly TimeOnly DefaultReportClose = new(18, 0);
    private const string DefaultOutOfHoursMessage =
        "Şu anda mesai saatleri dışındayız. Mesajınızı aldık; müşteri temsilcimiz mesai başladığında size buradan yanıt verecek.";

    private static readonly string[] DayNames = ["Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Açık günler: 1 Pazartesi ... 7 Pazar.</summary>
    private readonly SortedDictionary<int, (TimeOnly Open, TimeOnly Close)> _days;
    private readonly string _outOfHoursMessage;

    private StorefrontWorkingHours(SortedDictionary<int, (TimeOnly Open, TimeOnly Close)> days, string? outOfHoursMessage)
    {
        _days = days;
        _outOfHoursMessage = string.IsNullOrWhiteSpace(outOfHoursMessage) ? DefaultOutOfHoursMessage : outOfHoursMessage.Trim();
    }

    /// <summary>Widget'ın mesai saatleri; ayar kapalıysa ya da açık gün yoksa null (ziyaretçiye mesai bilgisi verilmez).</summary>
    public static StorefrontWorkingHours? For(StorefrontWidget widget)
    {
        if (!widget.IsWorkingHoursEnabled)
            return null;
        var days = ToSchedule(ReadDays(widget.WorkingHoursJson));
        return days.Count == 0 ? null : new StorefrontWorkingHours(days, widget.OutOfHoursMessage);
    }

    /// <summary>
    /// Raporun mesai hesabı: mesai bildirimi kapalı olsa da girilen saatler. Hiç gün girilmemişse hafta içi 09:00–18:00
    /// sayılır (IsDefault).
    /// </summary>
    public static (StorefrontWorkingHours Hours, bool IsDefault) ForReport(string? workingHoursJson)
    {
        var days = ToSchedule(ReadDays(workingHoursJson));
        if (days.Count > 0)
            return (new StorefrontWorkingHours(days, null), false);

        var weekdays = new SortedDictionary<int, (TimeOnly Open, TimeOnly Close)>();
        for (var day = 1; day <= 5; day++)
            weekdays[day] = (DefaultReportOpen, DefaultReportClose);
        return (new StorefrontWorkingHours(weekdays, null), true);
    }

    /// <summary>Türkiye saatiyle verilen an mesai içinde mi; 23:59'da biten gün gece yarısına kadar sayılır.</summary>
    public bool IsWorkingTime(DateTime turkeyTime)
    {
        if (!_days.TryGetValue(DayNumber(turkeyTime), out var hours))
            return false;
        var time = TimeOnly.FromDateTime(turkeyTime);
        return time >= hours.Open && (hours.Close == EndOfDay || time < hours.Close);
    }

    /// <summary>"Pazartesi–Cuma 09:00–18:00, Cumartesi 10:00–14:00".</summary>
    public string ScheduleText => Summary();

    public static StorefrontWorkingHoursSettings ToSettings(StorefrontWidget widget)
        => new(widget.IsWorkingHoursEnabled, ReadDays(widget.WorkingHoursJson), widget.OutOfHoursMessage);

    /// <summary>Panelden gelen ayarı doğrulayıp widget'a yazar. Kapatılınca girilen günler silinmez.</summary>
    public static void Apply(StorefrontWidget widget, StorefrontWorkingHoursSettings settings)
    {
        var days = settings.Days ?? [];
        var schedule = ToSchedule(days);
        if (schedule.Count != days.Count)
            throw StorefrontErrors.WorkingHoursInvalid;
        if (settings.IsEnabled && schedule.Count == 0)
            throw StorefrontErrors.WorkingHoursRequired;

        var message = settings.OutOfHoursMessage?.Trim();
        if (message?.Length > MaxMessageLength)
            throw StorefrontErrors.OutOfHoursMessageTooLong(MaxMessageLength);

        widget.IsWorkingHoursEnabled = settings.IsEnabled;
        widget.WorkingHoursJson = schedule.Count == 0
            ? null
            : JsonSerializer.Serialize(schedule.Select(d => new StorefrontWorkingDay(d.Key, Format(d.Value.Open), Format(d.Value.Close))), Json);
        widget.OutOfHoursMessage = string.IsNullOrEmpty(message) ? null : message;
    }

    /// <summary>Sohbetin görüneceği zamanı yazar (null: kayıtlı değer kalır); saate bağlıysa en az bir açık gün ister.</summary>
    public static void ApplyVisibility(StorefrontWidget widget, string? mode)
    {
        var value = mode?.Trim().ToLowerInvariant() ?? widget.VisibilityMode;
        if (value is not (StorefrontCodes.VisibilityModes.Always or StorefrontCodes.VisibilityModes.Within or StorefrontCodes.VisibilityModes.Outside))
            throw StorefrontErrors.VisibilityModeInvalid;
        if (value != StorefrontCodes.VisibilityModes.Always && ToSchedule(ReadDays(widget.WorkingHoursJson)).Count == 0)
            throw StorefrontErrors.VisibilityHoursRequired;

        widget.VisibilityMode = value;
    }

    /// <summary>
    /// Sohbet düğmesi şu an görünsün mü ve bu kaç saniye sonra değişir (hep aynıysa null). Mesai bildirimi kapalıyken de
    /// çalışır. 23:59'da biten gün gece yarısına kadar sayılır: bütün gün açık günlerin arasında düğme kaybolup gelmesin.
    /// </summary>
    public static (bool IsVisible, int? ChangesInSeconds) GetVisibility(StorefrontWidget widget, DateTime utcNow)
    {
        if (widget.VisibilityMode == StorefrontCodes.VisibilityModes.Always)
            return (true, null);
        var days = ToSchedule(ReadDays(widget.WorkingHoursJson));
        if (days.Count == 0)
            return (true, null);

        var now = ToTurkeyTime(utcNow);
        var isOpen = false;
        var change = new StorefrontWorkingHours(days, null).NextOpening(now);
        if (days.TryGetValue(DayNumber(now), out var today))
        {
            var closing = today.Close == EndOfDay ? now.Date.AddDays(1) : now.Date + today.Close.ToTimeSpan();
            if (now >= now.Date + today.Open.ToTimeSpan() && now < closing)
                (isOpen, change) = (true, closing);
        }

        var isVisible = isOpen == (widget.VisibilityMode == StorefrontCodes.VisibilityModes.Within);
        return (isVisible, (int)Math.Ceiling((change - now).TotalSeconds));
    }

    public bool IsOpen(DateTime utcNow)
    {
        var now = ToTurkeyTime(utcNow);
        var time = TimeOnly.FromDateTime(now);
        return _days.TryGetValue(DayNumber(now), out var hours) && time >= hours.Open && time < hours.Close;
    }

    /// <summary>
    /// Verilen andan mesai içinde sayılan süre sonrası (UTC). Mesai kapalıysa ya da süre dolmadan bitiyorsa süre bir sonraki
    /// mesainin başından sayılır.
    /// </summary>
    public DateTime AddWorkingTime(DateTime utcNow, TimeSpan duration)
        => IsOpen(utcNow) && IsOpen(utcNow + duration)
            ? utcNow + duration
            : ToUtc(NextOpening(ToTurkeyTime(utcNow))) + duration;

    public StorefrontWorkingHoursInfo GetInfo(DateTime utcNow)
    {
        var isOpen = IsOpen(utcNow);
        return new StorefrontWorkingHoursInfo(isOpen, Summary(), isOpen ? null : NextOpeningText(utcNow));
    }

    /// <summary>Mesai dışında temsilciye yazan ziyaretçiye giden metin: firmanın mesajı ve altında mesai saatleri.</summary>
    public string OutOfHoursText(DateTime utcNow)
        => $"{_outOfHoursMessage}\n\nMesai saatlerimiz: {Summary()}\nBir sonraki mesai: {NextOpeningText(utcNow)}";

    /// <summary>İki an aynı kapalı sürede mi (arada mesai başlamadı)? Mesai dışı bilgisi bir kapalı sürede bir kez gider.</summary>
    public bool IsSameClosedPeriod(DateTime firstUtc, DateTime secondUtc)
        => !IsOpen(firstUtc) && !IsOpen(secondUtc) && NextOpening(ToTurkeyTime(firstUtc)) == NextOpening(ToTurkeyTime(secondUtc));

    /// <summary>"13 Aralık Pazar 21:40" (AI talimatında şu anki zaman).</summary>
    public static string NowText(DateTime utcNow)
    {
        var now = ToTurkeyTime(utcNow);
        return $"{now.ToString("d MMMM", CultureInfo.GetCultureInfo("tr-TR"))} {DayNames[DayNumber(now) - 1]} {now.ToString(TimeFormat, CultureInfo.InvariantCulture)}";
    }

    /// <summary>Saatleri aynı olan ardışık günler birleşir: "Pazartesi–Cuma 09:00–18:00, Cumartesi 10:00–14:00".</summary>
    private string Summary()
    {
        var groups = new List<(int First, int Last, (TimeOnly Open, TimeOnly Close) Hours)>();
        foreach (var (day, hours) in _days)
        {
            if (groups.Count > 0 && groups[^1] is var last && last.Last == day - 1 && last.Hours == hours)
                groups[^1] = (last.First, day, hours);
            else
                groups.Add((day, day, hours));
        }

        return string.Join(", ", groups.Select(g => $"{DayRange(g.First, g.Last)} {Format(g.Hours.Open)}–{Format(g.Hours.Close)}"));
    }

    private static string DayRange(int first, int last)
        => first == last ? DayNames[first - 1]
            : last - first + 1 == DaysInWeek ? "Her gün"
            : $"{DayNames[first - 1]}–{DayNames[last - 1]}";

    private string NextOpeningText(DateTime utcNow)
    {
        var now = ToTurkeyTime(utcNow);
        var next = NextOpening(now);
        var day = (next.Date - now.Date).Days switch
        {
            0 => "bugün",
            1 => "yarın",
            _ => DayNames[DayNumber(next) - 1],
        };
        return $"{day} {next.ToString(TimeFormat, CultureInfo.InvariantCulture)}";
    }

    /// <summary>Verilen andan sonraki ilk mesai başlangıcı (Türkiye saati); en az bir açık gün olduğundan her zaman vardır.</summary>
    private DateTime NextOpening(DateTime now)
        => Enumerable.Range(0, DaysInWeek + 1)
            .Select(offset => now.Date.AddDays(offset))
            .Where(date => _days.ContainsKey(DayNumber(date)))
            .Select(date => date + _days[DayNumber(date)].Open.ToTimeSpan())
            .First(opening => opening > now);

    /// <summary>Geçerli ve tekrarsız günler; geçersiz kayıt atlanır.</summary>
    private static SortedDictionary<int, (TimeOnly Open, TimeOnly Close)> ToSchedule(IReadOnlyList<StorefrontWorkingDay> days)
    {
        var schedule = new SortedDictionary<int, (TimeOnly Open, TimeOnly Close)>();
        foreach (var day in days)
        {
            if (day is not null && day.Day is >= 1 and <= DaysInWeek
                && TryParse(day.OpenTime, out var open) && TryParse(day.CloseTime, out var close) && open < close)
                schedule[day.Day] = (open, close);
        }

        return schedule;
    }

    private static IReadOnlyList<StorefrontWorkingDay> ReadDays(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<StorefrontWorkingDay>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            // Bozuk kayıt sohbeti durdurmaz; mesai saati girilmemiş sayılır.
            return [];
        }
    }

    private static bool TryParse(string? value, out TimeOnly time)
        => TimeOnly.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static string Format(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static int DayNumber(DateTime date) => date.DayOfWeek == DayOfWeek.Sunday ? DaysInWeek : (int)date.DayOfWeek;

    public static DateTime ToTurkeyTime(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));

    private static DateTime ToUtc(DateTime turkeyTime)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(turkeyTime, DateTimeKind.Unspecified), TimeZoneInfo.FindSystemTimeZoneById(TurkeyTimeZoneId));
}
