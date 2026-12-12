using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Extension.Application.DTOs.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Listeyi Excel tablosuna çevirir: türü bilinen liste kendi düzeniyle (<see cref="ExportLayout"/>), bilinmeyen ya da
/// düzene uymayan liste genel düzenle (<see cref="GenericSheetBuilder"/>) yazılır.
/// </summary>
internal static class ExportSheetBuilder
{
    internal static ExportSheet Build(MarketplaceListResult list)
    {
        var layout = ExportLayout.Find(list.Kind);

        return (layout is null ? null : TryBuild(layout, list.Records)) ?? GenericSheetBuilder.Build(list.Records);
    }

    /// <summary>Anahtar kolonlardan hiçbiri dolmadıysa null.</summary>
    private static ExportSheet? TryBuild(ExportLayout layout, IReadOnlyList<JsonElement> records)
    {
        var rows = records.SelectMany(record => Expand(record, layout.LineLists)).ToList();
        var columns = layout.Columns
            .Select(column => (Column: column, Cells: rows.ConvertAll(row => column.Read(row))))
            .Where(item => item.Cells.Exists(cell => cell is not null))
            .ToList();

        var headers = columns.Select(item => item.Column.Header).ToHashSet();
        if (!layout.KeyHeaders.Any(headers.Contains))
            return null;

        columns.RemoveAll(item => item.Column.FallbackFor is { } preferred && headers.Contains(preferred));

        return new ExportSheet(
            [.. columns.Select(item => new ExportSheetColumn(item.Column.Header, item.Column.Kind))],
            [.. Enumerable.Range(0, rows.Count).Select(index => columns.Select(item => item.Cells[index]).ToArray())],
            records.Count);
    }

    /// <summary>Kaydı alt satırlarına açar; alt satırı olmayan kayıt tek satırdır.</summary>
    private static IEnumerable<ExportRow> Expand(JsonElement element, IReadOnlyList<string> lineLists)
    {
        var record = new ExportNode(element);
        var lineList = lineLists
            .Select(name => record.Find(name))
            .FirstOrDefault(value => value is { ValueKind: JsonValueKind.Array });

        var lines = lineList?.EnumerateArray().Where(line => line.ValueKind == JsonValueKind.Object).ToList() ?? [];
        if (lines.Count == 0)
            return [new ExportRow(record, Line: null, HasLineList: lineList is not null, IsFirstLine: true)];

        return lines.Select((line, index) => new ExportRow(record, new ExportNode(line), HasLineList: true, IsFirstLine: index == 0));
    }
}
