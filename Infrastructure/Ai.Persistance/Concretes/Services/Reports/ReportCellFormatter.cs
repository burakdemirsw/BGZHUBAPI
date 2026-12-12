using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Hücreyi ekranda ve mailde okunacak metne çevirir (1.234,50 · 12.12.2026).</summary>
internal static class ReportCellFormatter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static bool IsNumeric(ExportSheetColumn column) => column.Kind is ExportValueKind.Number or ExportValueKind.Money;

    internal static List<string?> FormatRow(ExportSheet sheet, object?[] row)
        => [.. row.Select((value, index) => Format(value, sheet.Columns[index].Kind))];

    private static string? Format(object? value, ExportValueKind kind) => value switch
    {
        null => null,
        decimal number => number.ToString(kind == ExportValueKind.Money ? "#,##0.00" : "#,##0.##", Turkish),
        DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
        _ => value.ToString()
    };
}
