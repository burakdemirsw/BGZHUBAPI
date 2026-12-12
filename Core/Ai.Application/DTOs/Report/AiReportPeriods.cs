using System;
using System.Collections.Generic;
using System.Linq;

namespace Ai.Application.DTOs.Report;

/// <summary>Dönemin ilk ve son günü (ikisi de dahil, Türkiye saati).</summary>
public sealed record AiReportDateRange(DateOnly Start, DateOnly End)
{
    public override string ToString() => Start == End ? $"{Start:dd.MM.yyyy}" : $"{Start:dd.MM.yyyy} - {End:dd.MM.yyyy}";
}

/// <summary>Raporun göreli dönemleri. Rapor her çalıştığında o günün tarihine göre yeniden hesaplanır.</summary>
public static class AiReportPeriods
{
    private sealed record Period(string Code, string Label, Func<DateOnly, AiReportDateRange> Resolve);

    private static readonly IReadOnlyList<Period> Periods =
    [
        new("today", "Bugün", today => new(today, today)),
        new("yesterday", "Dün", today => new(today.AddDays(-1), today.AddDays(-1))),
        new("last_7_days", "Son 7 gün", today => new(today.AddDays(-6), today)),
        new("last_30_days", "Son 30 gün", today => new(today.AddDays(-29), today)),
        new("this_week", "Bu hafta", today => new(StartOfWeek(today), today)),
        new("last_week", "Geçen hafta", today => new(StartOfWeek(today).AddDays(-7), StartOfWeek(today).AddDays(-1))),
        new("this_month", "Bu ay", today => new(StartOfMonth(today), today)),
        new("last_month", "Geçen ay", today => new(StartOfMonth(today).AddMonths(-1), StartOfMonth(today).AddDays(-1))),
        new("last_90_days", "Son 90 gün", today => new(today.AddDays(-89), today))
    ];

    public static IReadOnlyList<string> Codes { get; } = [.. Periods.Select(period => period.Code)];

    public static bool IsValid(string? code) => Find(code) is not null;

    public static string? LabelOf(string? code) => Find(code)?.Label;

    /// <exception cref="ArgumentException">Dönem kodu tanınmıyor.</exception>
    public static AiReportDateRange Resolve(string code, DateOnly today)
        => (Find(code) ?? throw new ArgumentException($"Dönem tanınmıyor: {code}", nameof(code))).Resolve(today);

    /// <summary>Verilen aralık bugüne göre bir döneme denk geliyorsa kodu; değilse null (sabit tarih).</summary>
    public static string? Infer(AiReportDateRange range, DateOnly today)
        => Periods.FirstOrDefault(period => period.Resolve(today) == range)?.Code;

    private static Period? Find(string? code)
        => Periods.FirstOrDefault(period => period.Code.Equals(code?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static DateOnly StartOfMonth(DateOnly date) => new(date.Year, date.Month, 1);
}
