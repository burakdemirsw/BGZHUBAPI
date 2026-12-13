using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Application.DTOs.Excel;
using Application.Services;
using ClosedXML.Excel;
using Domain.Exceptions;

namespace Persistance.Concretes.Services.Common;

/// <inheritdoc />
public sealed class ExcelSheetService : IExcelSheetService
{
    private const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string DefaultSheetName = "Kayıtlar";
    private const string GuideSheetName = "Nasıl Doldurulur";
    private const string OptionsSheetName = "Seçenekler";

    private const int MaxRows = 500;
    private const int MaxColumns = 30;
    private const int MaxOptions = 500;
    private const int MaxSheetNameLength = 31;
    private const int MinColumnWidth = 12;
    private const int MaxColumnWidth = 100;
    // .xlsx sıkıştırılmış bir pakettir; küçük dosya açılınca belleği doldurabilir.
    private const long MaxUncompressedBytes = 50L * 1024 * 1024;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <inheritdoc />
    public ExcelTemplateFile CreateTemplate(ExcelTemplateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var columns = request.Columns ?? [];
        if (columns.Count is 0 or > MaxColumns || columns.Any(c => string.IsNullOrWhiteSpace(c.Header)))
            throw AppErrors.ExcelInvalidRequest($"Şablonda adı yazılı 1 ile {MaxColumns} arasında kolon olmalıdır.");
        if (columns.Any(c => c.Options?.Count > MaxOptions))
            throw AppErrors.ExcelInvalidRequest($"Bir kolonda en fazla {MaxOptions} seçenek olabilir.");

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(ToSheetName(request.SheetName));
        var guide = workbook.Worksheets.Add(GuideSheetName);
        var options = workbook.Worksheets.Add(OptionsSheetName);

        for (var index = 0; index < columns.Count; index++)
            WriteColumn(sheet, options, columns[index], index + 1);
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        WriteGuide(guide, columns);
        options.Visibility = XLWorksheetVisibility.VeryHidden;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return new ExcelTemplateFile(ContentType, stream.ToArray());
    }

    /// <inheritdoc />
    public ExcelSheetResponse Read(Stream file)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            using var buffer = new MemoryStream();
            file.CopyTo(buffer);
            EnsureReasonableSize(buffer);

            using var workbook = new XLWorkbook(buffer);
            return ReadSheet(workbook);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            // Bozuk, şifreli ya da uzantısı değiştirilmiş dosyada kütüphane çok farklı hatalar atar; kullanıcı için hepsi aynıdır.
            throw AppErrors.ExcelInvalidRequest("Dosya okunamadı. Şifresiz bir Excel dosyası (.xlsx) seçin.");
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // ŞABLON
    // ══════════════════════════════════════════════════════════════════════════════

    private static void WriteColumn(IXLWorksheet sheet, IXLWorksheet options, ExcelTemplateColumn column, int number)
    {
        var header = column.Header.Trim();
        var sheetColumn = sheet.Column(number);
        sheetColumn.Width = Math.Clamp(column.Width ?? header.Length + 4, MinColumnWidth, MaxColumnWidth);
        // Metin biçimi: "00123" gibi kodların başındaki sıfırlar silinmesin, uzun barkod üslü yazılmasın.
        sheetColumn.Style.NumberFormat.Format = "@";
        sheetColumn.Style.Alignment.WrapText = true;
        sheetColumn.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        sheet.Cell(1, number).Value = header;

        var values = column.Options?.Where(o => !string.IsNullOrWhiteSpace(o)).ToList() ?? [];
        if (values.Count == 0)
            return;

        for (var index = 0; index < values.Count; index++)
            options.Cell(index + 1, number).Value = values[index].Trim();
        // Seçenekler hücreye yazılamaz (255 karakter sınırı, virgüllü ad bölünür); gizli sayfadaki aralık gösterilir.
        sheet.Range(2, number, MaxRows + 1, number).CreateDataValidation()
            .List(options.Range(1, number, values.Count, number), true);
    }

    private static void WriteGuide(IXLWorksheet guide, List<ExcelTemplateColumn> columns)
    {
        string[] headers = ["Kolon", "Zorunlu", "Ne yazılır", "Örnek"];
        for (var index = 0; index < headers.Length; index++)
            guide.Cell(1, index + 1).Value = headers[index];

        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            guide.Cell(index + 2, 1).Value = column.Header.Trim();
            guide.Cell(index + 2, 2).Value = column.IsRequired ? "Evet" : "Hayır";
            guide.Cell(index + 2, 3).Value = column.Description ?? string.Empty;
            guide.Cell(index + 2, 4).Value = column.Sample ?? string.Empty;
        }

        guide.Row(1).Style.Font.Bold = true;
        guide.Column(1).Width = 20;
        guide.Column(2).Width = 10;
        guide.Column(3).Width = 60;
        guide.Column(4).Width = 60;
        guide.Columns(1, headers.Length).Style.Alignment.WrapText = true;
        guide.Columns(1, headers.Length).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
    }

    private static string ToSheetName(string? name)
    {
        var cleaned = string.Concat((name ?? string.Empty).Where(c => !@"[]*?/\:'".Contains(c))).Trim();
        if (cleaned.Length == 0 || cleaned is GuideSheetName or OptionsSheetName)
            return DefaultSheetName;
        return cleaned.Length <= MaxSheetNameLength ? cleaned : cleaned[..MaxSheetNameLength];
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // OKUMA
    // ══════════════════════════════════════════════════════════════════════════════

    private static void EnsureReasonableSize(MemoryStream buffer)
    {
        buffer.Position = 0;
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (archive.Entries.Sum(e => e.Length) > MaxUncompressedBytes)
                throw AppErrors.ExcelInvalidRequest("Dosya çok büyük. Kayıtları birkaç dosyaya bölüp ayrı ayrı yükleyin.");
        }
        buffer.Position = 0;
    }

    private static ExcelSheetResponse ReadSheet(XLWorkbook workbook)
    {
        var sheet = workbook.Worksheets.FirstOrDefault(w => w.Visibility == XLWorksheetVisibility.Visible);
        var headerRow = sheet?.FirstRowUsed(XLCellsUsedOptions.Contents);
        if (sheet is null || headerRow is null)
            throw AppErrors.ExcelInvalidRequest("Dosyanın ilk sayfası boş.");

        var columnCount = headerRow.LastCellUsed(XLCellsUsedOptions.Contents).Address.ColumnNumber;
        if (columnCount > MaxColumns)
            throw AppErrors.ExcelInvalidRequest($"Dosyada en fazla {MaxColumns} kolon olabilir.");

        var headers = ReadCells(headerRow, columnCount);
        var rows = new List<ExcelSheetRow>();
        foreach (var row in sheet.RowsUsed(XLCellsUsedOptions.Contents).Where(r => r.RowNumber() > headerRow.RowNumber()))
        {
            var cells = ReadCells(row, columnCount);
            if (cells.All(c => c.Length == 0))
                continue;
            if (rows.Count == MaxRows)
                throw AppErrors.ExcelInvalidRequest($"Dosyada en fazla {MaxRows} satır olabilir. Kayıtları birkaç dosyaya bölüp ayrı ayrı yükleyin.");
            rows.Add(new ExcelSheetRow(row.RowNumber(), cells));
        }
        return new ExcelSheetResponse(headers, rows);
    }

    private static List<string> ReadCells(IXLRow row, int columnCount) =>
        Enumerable.Range(1, columnCount).Select(number => ReadText(row.Cell(number))).ToList();

    /// <summary>Formül hesaplanmaz, Excel'in kaydettiği son sonuç okunur.</summary>
    private static string ReadText(IXLCell cell)
    {
        var value = cell.HasFormula ? cell.CachedValue : cell.Value;
        var text = value.Type switch
        {
            XLDataType.Text => value.GetText(),
            XLDataType.Number => value.GetNumber().ToString("0.##########", Turkish),
            XLDataType.DateTime => ToDateText(value.GetDateTime()),
            XLDataType.Boolean => value.GetBoolean() ? "Evet" : "Hayır",
            XLDataType.TimeSpan => value.GetTimeSpan().ToString("c", CultureInfo.InvariantCulture),
            _ => string.Empty
        };
        return text.Trim();
    }

    private static string ToDateText(DateTime date) =>
        date.ToString(date.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", Turkish);
}
