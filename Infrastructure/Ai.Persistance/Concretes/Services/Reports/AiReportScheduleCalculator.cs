using System;
using Ai.Application.DTOs.Report;
using Ai.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Zamanlanmış raporun sıradaki gönderim zamanını hesaplar.</summary>
internal static class AiReportScheduleCalculator
{
    private const int DaysInWeek = 7;

    // Türkiye yıl boyu UTC+3'tür.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary><paramref name="utcNow"/> anından sonraki ilk gönderim (UTC).</summary>
    /// <remarks>Tek seferlik gönderimde seçilen andır; geçmişte kalabilir.</remarks>
    internal static DateTime Next(AiReportSchedule schedule, DateTime utcNow)
    {
        if (schedule is { Frequency: AiReportFrequencies.Once, RunDate: { } runDate })
            return ToUtc(At(runDate, schedule.SendMinute));

        var now = utcNow + TurkeyOffset;
        var today = DateOnly.FromDateTime(now);
        var first = FirstDay(schedule, today);

        var sendAt = At(first, schedule.SendMinute);
        if (sendAt <= now)
            sendAt = At(FollowingDay(schedule, first), schedule.SendMinute);

        return ToUtc(sendAt);
    }

    private static DateTime ToUtc(DateTime turkeyTime) => DateTime.SpecifyKind(turkeyTime - TurkeyOffset, DateTimeKind.Utc);

    /// <summary>Bugün ya da sonrasındaki ilk gönderim günü; aylıkta bu ayın günüdür, geçmişte kalabilir.</summary>
    private static DateOnly FirstDay(AiReportSchedule schedule, DateOnly today) => schedule.Frequency switch
    {
        AiReportFrequencies.Weekly => today.AddDays(((schedule.DayOfWeek ?? 1) - IsoDayOfWeek(today) + DaysInWeek) % DaysInWeek),
        AiReportFrequencies.Monthly => DayOfMonth(schedule, StartOfMonth(today)),
        _ => today
    };

    private static DateOnly FollowingDay(AiReportSchedule schedule, DateOnly day) => schedule.Frequency switch
    {
        AiReportFrequencies.Weekly => day.AddDays(DaysInWeek),
        AiReportFrequencies.Monthly => DayOfMonth(schedule, StartOfMonth(day).AddMonths(1)),
        _ => day.AddDays(1)
    };

    private static DateOnly DayOfMonth(AiReportSchedule schedule, DateOnly month)
        => month.AddDays(Math.Min(schedule.DayOfMonth ?? 1, DateTime.DaysInMonth(month.Year, month.Month)) - 1);

    private static DateOnly StartOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private static int IsoDayOfWeek(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? DaysInWeek : (int)date.DayOfWeek;

    private static DateTime At(DateOnly day, int minute) => day.ToDateTime(TimeOnly.MinValue).AddMinutes(minute);
}
