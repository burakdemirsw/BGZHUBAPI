using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using ClosedXML.Excel;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>Tabloyu Excel dosyasına yazar; ikinci sayfada listenin kaynağı ve adetleri durur.</summary>
internal static class ExportWorkbookWriter
{
    internal const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string InfoSheetName = "Bilgi";
    private const string DefaultSheetName = "Rapor";
    private const string DateFormat = "dd.mm.yyyy";
    private const string DateTimeFormat = "dd.mm.yyyy hh:mm";
    private const string MoneyFormat = "#,##0.00";

    private const int MaxSheetNameLength = 31;
    private const int MaxCellLength = 32_767;
    private const int MinColumnWidth = 10;
    private const int MaxColumnWidth = 60;

    // Genişlik ilk satırlardan ölçülür; binlerce satırın ölçülmesi dosyayı geciktirir.
    private const int WidthSampleRows = 500;

    /// <param name="preparedAt">Türkiye saatiyle hazırlanma zamanı.</param>
    /// <param name="period">Listenin dönemi; boşsa bilgi sayfasına yazılmaz.</param>
    /// <param name="totals">Listenin altına kalın yazılan genel toplam satırı (kolonlarla aynı sırada).</param>
    internal static byte[] Write(ExportSheet sheet, string title, DateTime preparedAt, bool isTruncated, string? period = null, object?[]? totals = null)
    {
        using var workbook = new XLWorkbook();
        WriteList(workbook.Worksheets.Add(ToSheetName(title)), sheet, totals);
        WriteInfo(workbook.Worksheets.Add(InfoSheetName), sheet, title, preparedAt, isTruncated, period);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteList(IXLWorksheet worksheet, ExportSheet sheet, object?[]? totals)
    {
        for (var index = 0; index < sheet.Columns.Count; index++)
        {
            var column = worksheet.Column(index + 1);
            column.Width = ResolveWidth(sheet, index);
            column.Style.NumberFormat.Format = ResolveFormat(sheet, index);
            worksheet.Cell(1, index + 1).Value = sheet.Columns[index].Header;
        }

        for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
            WriteRow(worksheet, rowIndex + 2, sheet.Rows[rowIndex]);

        if (totals is not null)
        {
            // Süzgecin dışında kalır; liste sıralanınca toplam satırı yerinden oynamaz.
            WriteRow(worksheet, sheet.Rows.Count + 2, totals);
            worksheet.Row(sheet.Rows.Count + 2).Style.Font.Bold = true;
        }

        worksheet.Row(1).Style.Font.Bold = true;
        worksheet.SheetView.FreezeRows(1);
        worksheet.Range(1, 1, sheet.Rows.Count + 1, sheet.Columns.Count).SetAutoFilter();
    }

    private static void WriteRow(IXLWorksheet worksheet, int rowNumber, object?[] cells)
    {
        for (var columnIndex = 0; columnIndex < cells.Length; columnIndex++)
        {
            if (cells[columnIndex] is { } value)
                worksheet.Cell(rowNumber, columnIndex + 1).Value = ToCellValue(value);
        }
    }

    private static void WriteInfo(IXLWorksheet worksheet, ExportSheet sheet, string title, DateTime preparedAt, bool isTruncated, string? period)
    {
        var lines = new List<(string Name, XLCellValue Value)>
        {
            ("Liste", title),
            ("Hazırlanma", preparedAt),
            ("Kayıt adedi", sheet.RecordCount),
            ("Satır adedi", sheet.Rows.Count)
        };

        if (period is not null)
            lines.Insert(1, ("Dönem", period));

        if (isTruncated)
            lines.Add(("Uyarı", "Liste çok uzun olduğu için tamamı alınamadı. Tarih aralığını daraltıp yeniden indirin."));

        for (var index = 0; index < lines.Count; index++)
        {
            worksheet.Cell(index + 1, 1).Value = lines[index].Name;
            worksheet.Cell(index + 1, 2).Value = lines[index].Value;
        }

        worksheet.Column(1).Style.Font.Bold = true;
        worksheet.Column(1).Width = 16;
        worksheet.Column(2).Width = 40;
        worksheet.Column(2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        worksheet.Cell(2, 2).Style.NumberFormat.Format = DateTimeFormat;
    }

    private static XLCellValue ToCellValue(object value) => value switch
    {
        decimal number => number,
        DateTime date => date,
        _ => CleanText(value.ToString()!)
    };

    /// <summary>Excel'in kabul etmediği denetim karakterleri (müşteri mesajlarında olabilir) atılır, uzun metin kesilir.</summary>
    private static string CleanText(string text)
    {
        var cleaned = text.All(IsAllowedCharacter) ? text : string.Concat(text.Where(IsAllowedCharacter));
        return cleaned.Length <= MaxCellLength ? cleaned : cleaned[..MaxCellLength];
    }

    private static bool IsAllowedCharacter(char character) => XmlConvert.IsXmlChar(character) || char.IsSurrogate(character);

    private static string ResolveFormat(ExportSheet sheet, int columnIndex) => sheet.Columns[columnIndex].Kind switch
    {
        ExportValueKind.Money => MoneyFormat,
        ExportValueKind.Date => HasTime(sheet, columnIndex) ? DateTimeFormat : DateFormat,
        ExportValueKind.Text => "@",
        _ => "General"
    };

    private static bool HasTime(ExportSheet sheet, int columnIndex)
        => sheet.Rows.Any(row => row[columnIndex] is DateTime date && date.TimeOfDay != TimeSpan.Zero);

    private static double ResolveWidth(ExportSheet sheet, int columnIndex)
    {
        var header = sheet.Columns[columnIndex].Header.Length + 4;
        var content = sheet.Rows
            .Take(WidthSampleRows)
            .Select(row => row[columnIndex] switch
            {
                null => 0,
                DateTime => DateTimeFormat.Length,
                decimal number => number.ToString("N2", CultureInfo.InvariantCulture).Length,
                var value => value.ToString()!.Length
            })
            .DefaultIfEmpty(0)
            .Max();

        return Math.Clamp(Math.Max(header, content + 2), MinColumnWidth, MaxColumnWidth);
    }

    private static string ToSheetName(string title)
    {
        var name = string.Concat(title.Where(character => !@"[]*?/\:'".Contains(character))).Trim();
        if (name.Length == 0)
            return DefaultSheetName;

        return name.Length <= MaxSheetNameLength ? name : name[..MaxSheetNameLength];
    }
}
