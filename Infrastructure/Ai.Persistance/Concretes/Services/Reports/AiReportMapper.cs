using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;
using Ai.Domain.Entities;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;
using Domain.Entities;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Rapor kayıtlarını ve sonucunu yanıt modellerine çevirir.</summary>
internal static class AiReportMapper
{
    // Ekranda sayfalanan satırlar; tamamı Excel'dedir.
    private const int MaxScreenRows = 1_000;

    internal static AiReportResponse ToResponse(AiReport report, Guid userId)
    {
        var period = AiReportAccess.ReadDefinition(report).Period;
        return new AiReportResponse(
            report.Id,
            report.Name,
            report.Description,
            report.IsShared,
            report.CreatedUserId == userId,
            FullName(report.CreatedUser),
            period,
            AiReportPeriods.LabelOf(period) ?? report.FixedRange,
            report.SupportsPeriod,
            report.ConversationId,
            report.LastRunDate,
            report.LastRowCount,
            report.CreatedDate,
            // Alıcılar başkasının adresleridir; yalnız raporu yazan görür.
            report.CreatedUserId == userId ? ToResponses(report.Schedules) : [],
            report.Command);
    }

    private static List<AiReportScheduleResponse> ToResponses(IEnumerable<AiReportSchedule> schedules)
        => [.. schedules.OrderByDescending(schedule => schedule.IsActive).ThenBy(schedule => schedule.NextRunDate).Select(ToResponse)];

    internal static AiReportScheduleResponse ToResponse(AiReportSchedule schedule)
        => new(
            schedule.Id,
            schedule.Frequency,
            schedule.RunDate,
            schedule.DayOfWeek,
            schedule.DayOfMonth,
            AiReportScheduleTiming.FormatTime(schedule),
            AiReportRecipients.Split(schedule.Recipients),
            schedule.Note,
            schedule.SkipIfEmpty,
            schedule.IsActive,
            schedule.NextRunDate);

    internal static AiReportResultResponse ToResponse(AiReportRun run, AiReportDefinition definition)
    {
        var sheet = run.Table.Sheet;
        return new AiReportResultResponse(
            AiReportPeriods.LabelOf(run.Period),
            run.Range?.ToString(),
            [.. sheet.Columns.Select(column => new AiReportColumnResponse(column.Header, ReportCellFormatter.IsNumeric(column)))],
            [.. sheet.Rows.Take(MaxScreenRows).Select(row => ReportCellFormatter.FormatRow(sheet, row))],
            run.Table.Totals is { } totals ? ReportCellFormatter.FormatRow(sheet, totals) : null,
            sheet.Rows.Count,
            sheet.RecordCount,
            run.IsTruncated,
            run.PreparedAt,
            AiReportDescriber.Describe(definition, run.SourceTitles));
    }

    internal static AiChatExportFile ToFile(AiReportRun run, string title)
        => ExportFileBuilder.Build(run.Table.Sheet, title, run.PreparedAt, run.IsTruncated, run.PeriodText, run.Table.Totals);

    internal static string FullName(User? user) => user is null ? string.Empty : $"{user.Name} {user.LastName}".Trim();
}
