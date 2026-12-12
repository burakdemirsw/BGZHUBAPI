using System;
using System.Globalization;
using Ai.Application.DTOs.Report;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Zamanlamanın gününü ve saatini denetler, zamanlamaya yazar ve kullanıcıya okunur metne çevirir.</summary>
internal static class AiReportScheduleTiming
{
    private const string TimeFormat = "HH:mm";
    private const int MaxDaysAhead = 366;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static bool IsRepeating(string frequency) => frequency != AiReportFrequencies.Once;

    /// <summary>Sabit tarihli rapor her seferinde aynı sonucu verir; yalnız bir kez gönderilebilir.</summary>
    internal static void EnsureSchedulable(string frequency, bool supportsPeriod, string? period)
    {
        if (IsRepeating(frequency) && supportsPeriod && period is null)
            throw AppErrors.AiReportInvalidRequest("Sabit tarihli rapor düzenli gönderilemez; önce raporun dönemini seçin (ör. Dün, Geçen hafta).");
    }

    /// <summary>İstekteki sıklığı, günü ve saati zamanlamaya yazar; sıradaki gönderim zamanını hesaplar.</summary>
    internal static void Apply(AiReportSchedule schedule, SaveAiReportScheduleRequest request, DateTime utcNow)
    {
        if (!TimeOnly.TryParseExact(request.SendTime, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var sendTime))
            throw AppErrors.AiReportInvalidRequest("Gönderim saatini seçin (ör. 08:30).");

        schedule.Frequency = request.Frequency;
        schedule.RunDate = null;
        schedule.DayOfWeek = null;
        schedule.DayOfMonth = null;
        schedule.SendMinute = sendTime.Hour * 60 + sendTime.Minute;

        switch (request.Frequency)
        {
            case AiReportFrequencies.Once:
                schedule.RunDate = request.RunDate ?? throw AppErrors.AiReportInvalidRequest("Gönderim tarihini seçin.");
                break;
            case AiReportFrequencies.Daily:
                break;
            case AiReportFrequencies.Weekly:
                schedule.DayOfWeek = EnsureInRange(request.DayOfWeek, 7, "Haftanın gününü seçin.");
                break;
            case AiReportFrequencies.Monthly:
                schedule.DayOfMonth = EnsureInRange(request.DayOfMonth, 31, "Ayın gününü seçin.");
                break;
            default:
                throw AppErrors.AiReportInvalidRequest("Gönderim sıklığını seçin.");
        }

        schedule.NextRunDate = AiReportScheduleCalculator.Next(schedule, utcNow);
        if (schedule.NextRunDate <= utcNow)
            throw AppErrors.AiReportInvalidRequest("Gönderim zamanı geçmişte kaldı; ileri bir tarih ve saat seçin.");
        if (schedule.NextRunDate > utcNow.AddDays(MaxDaysAhead))
            throw AppErrors.AiReportInvalidRequest("Gönderim tarihi en fazla bir yıl sonrası olabilir.");
    }

    internal static string FormatTime(AiReportSchedule schedule)
        => TimeOnly.MinValue.AddMinutes(schedule.SendMinute).ToString(TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Örn. "20.12.2026 Pazar 09:00, bir kez" ya da "Her hafta Pazartesi 08:30" (Türkiye saati).</summary>
    internal static string Describe(AiReportSchedule schedule)
    {
        var time = FormatTime(schedule);
        return schedule.Frequency switch
        {
            AiReportFrequencies.Once => $"{schedule.RunDate?.ToString("dd.MM.yyyy dddd", Turkish)} {time}, bir kez",
            AiReportFrequencies.Weekly => $"Her hafta {DayName(schedule.DayOfWeek ?? 1)} {time}",
            AiReportFrequencies.Monthly => $"Her ayın {schedule.DayOfMonth}. günü {time}",
            _ => $"Her gün {time}"
        };
    }

    private static string DayName(int isoDay) => Turkish.DateTimeFormat.GetDayName((DayOfWeek)(isoDay % 7));

    private static int EnsureInRange(int? day, int max, string message)
        => day is { } value && value >= 1 && value <= max ? value : throw AppErrors.AiReportInvalidRequest(message);
}
