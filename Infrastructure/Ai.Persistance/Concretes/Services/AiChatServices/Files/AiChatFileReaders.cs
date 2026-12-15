#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>PDF'in metni, sayfa başlıklarıyla. Taranmış PDF'te metin yoktur, satır dönmez.</summary>
internal static class PdfFileReader
{
    private const int MaxPages = 500;

    public static AiChatFileText Read(byte[] content)
    {
        using var document = PdfDocument.Open(content);
        var lines = new List<string>();
        foreach (var page in document.GetPages().Take(MaxPages))
        {
            var text = ContentOrderTextExtractor.GetText(page);
            if (string.IsNullOrWhiteSpace(text))
                continue;

            lines.Add($"--- Sayfa {page.Number} ---");
            lines.AddRange(text.Split('\n'));
        }

        return AiChatFileText.FromLines(lines, document.NumberOfPages, document.NumberOfPages > MaxPages);
    }
}

/// <summary>Word belgesinin paragrafları ve tabloları, belgedeki sırayla.</summary>
internal static class WordFileReader
{
    public static AiChatFileText Read(byte[] content)
    {
        ZipSizeGuard.EnsureReasonable(content);
        using var stream = new MemoryStream(content, writable: false);
        using var document = WordprocessingDocument.Open(stream, isEditable: false);
        var body = document.MainDocumentPart?.Document?.Body;
        return AiChatFileText.FromLines(body is null ? [] : body.ChildElements.SelectMany(ReadBlock));
    }

    private static IEnumerable<string> ReadBlock(DocumentFormat.OpenXml.OpenXmlElement element) => element switch
    {
        Paragraph paragraph => ReadText(paragraph).Split('\n'),
        Table table => table.Descendants<TableRow>().Select(row => string.Join(" | ", row.Elements<TableCell>()
            .Select(cell => string.Join(" ", cell.Descendants<Paragraph>().Select(ReadText)).Replace('\n', ' ').Trim()))),
        // İçerik denetimi gibi sarmalayıcılar
        _ => element.ChildElements.SelectMany(ReadBlock)
    };

    private static string ReadText(Paragraph paragraph)
        => string.Concat(paragraph.Descendants().Select(element => element switch
        {
            Text text => text.Text,
            TabChar => " ",
            Break or CarriageReturn => "\n",
            _ => string.Empty
        }));
}

/// <summary>Excel'in görünen sayfaları. Formül hesaplanmaz, Excel'in kaydettiği son sonuç okunur.</summary>
internal static class ExcelFileReader
{
    private const int MaxColumns = 100;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static AiChatFileText Read(byte[] content)
    {
        ZipSizeGuard.EnsureReasonable(content);
        using var stream = new MemoryStream(content, writable: false);
        using var workbook = new XLWorkbook(stream);
        var sheets = workbook.Worksheets.Where(sheet => sheet.Visibility == XLWorksheetVisibility.Visible).ToList();
        return AiChatFileText.FromTables(sheets.Select(ReadSheet), sheets.Count);
    }

    private static AiChatFileTableSource ReadSheet(IXLWorksheet sheet)
    {
        var lastColumn = Math.Min(sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 0, MaxColumns);
        var rows = lastColumn == 0
            ? []
            : sheet.RowsUsed(XLCellsUsedOptions.Contents)
                .Select(row => new AiChatFileRow(Enumerable.Range(1, lastColumn).Select(number => ReadCell(row.Cell(number))).ToList()))
                .Where(row => row.Cells.Any(cell => cell.Text is { Length: > 0 }));
        return new AiChatFileTableSource($"Sayfa: {sheet.Name}", rows);
    }

    private static AiChatFileCell ReadCell(IXLCell cell)
    {
        var value = cell.HasFormula ? cell.CachedValue : cell.Value;
        return value.Type switch
        {
            XLDataType.Text => new AiChatFileCell(value.GetText()),
            XLDataType.Number => ReadNumber(value.GetNumber()),
            XLDataType.DateTime => new AiChatFileCell(ToDateText(value.GetDateTime())),
            XLDataType.Boolean => new AiChatFileCell(value.GetBoolean() ? "Evet" : "Hayır"),
            XLDataType.TimeSpan => new AiChatFileCell(value.GetTimeSpan().ToString("c", CultureInfo.InvariantCulture)),
            _ => new AiChatFileCell(null)
        };
    }

    private static AiChatFileCell ReadNumber(double number)
        => new(number.ToString("0.##########", Turkish), Math.Abs(number) < 1e15 ? (decimal)number : null);

    private static string ToDateText(DateTime date)
        => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", Turkish);
}

/// <summary>CSV: ayraç (; , sekme |) ve sayı biçimi (1.234,56 / 1,234.56) dosyadan anlaşılır.</summary>
internal static class CsvFileReader
{
    private const int MaxColumns = 100;
    private const int SampleLength = 8_000;
    private static readonly char[] Delimiters = [';', ',', '\t', '|'];

    public static AiChatFileText Read(byte[] content)
    {
        var text = TextFileReader.Decode(content);
        var rows = ParseRows(text, FindDelimiter(text))
            .Where(row => row.Exists(cell => cell.Length > 0))
            .ToList();
        if (rows.Count == 0)
            return AiChatFileText.FromLines([]);

        var formats = Enumerable.Range(0, Math.Min(rows.Max(row => row.Count), MaxColumns))
            .Select(index => CsvNumberFormat.Detect(rows.Skip(1).Where(row => index < row.Count).Select(row => row[index])))
            .ToList();
        var records = rows.Select((row, rowIndex) => new AiChatFileRow(row.Take(MaxColumns)
            .Select((cell, index) => new AiChatFileCell(cell, rowIndex == 0 ? null : CsvNumberFormat.Parse(cell, formats[index])))
            .ToList()));
        return AiChatFileText.FromTables([new AiChatFileTableSource("Tablo", records)], pageCount: null);
    }

    /// <summary>İlk satırlarda en çok geçen ayraç; tırnak içindekiler sayılmaz.</summary>
    private static char FindDelimiter(string text)
    {
        var counts = new int[Delimiters.Length];
        var isQuoted = false;
        foreach (var character in text.AsSpan(0, Math.Min(text.Length, SampleLength)))
        {
            if (character == '"')
                isQuoted = !isQuoted;
            else if (!isQuoted && Array.IndexOf(Delimiters, character) is >= 0 and var index)
                counts[index]++;
        }

        // Türkçe Excel ';' yazar ve ondalık virgül ',' olur; bu yüzden ';' geçiyorsa öncelik onundur
        return counts[0] > 0 && counts[0] * 2 >= counts[1] ? ';' : Delimiters[Array.IndexOf(counts, counts.Max())];
    }

    private static IEnumerable<List<string>> ParseRows(string text, char delimiter)
    {
        var row = new List<string>();
        var cell = new StringBuilder();
        var isQuoted = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (isQuoted)
            {
                if (character != '"')
                    cell.Append(character);
                else if (index + 1 < text.Length && text[index + 1] == '"')
                    cell.Append(text[++index]);
                else
                    isQuoted = false;
            }
            else if (character == '"' && cell.Length == 0)
            {
                isQuoted = true;
            }
            else if (character == delimiter)
            {
                row.Add(TakeCell(cell));
            }
            else if (character == '\n')
            {
                row.Add(TakeCell(cell));
                yield return row;
                row = [];
            }
            else if (character != '\r')
            {
                cell.Append(character);
            }
        }

        if (cell.Length == 0 && row.Count == 0)
            yield break;
        row.Add(TakeCell(cell));
        yield return row;
    }

    private static string TakeCell(StringBuilder cell)
    {
        var text = cell.ToString().Trim();
        cell.Clear();
        return text;
    }
}

/// <summary>Kolonun sayı biçimi; biçimi anlaşılmayan kolon (yalnız "1.234" gibi iki anlamlı değerler) sayı sayılmaz.</summary>
internal static class CsvNumberFormat
{
    private static readonly string[] CurrencyMarks = ["TL", "₺", "TRY"];

    /// <summary>Kolonun ondalık ayracı (',' ya da '.'); sayı kolonu değilse ya da anlaşılmıyorsa null.</summary>
    public static char? Detect(IEnumerable<string> values)
    {
        char? decimalSeparator = null;
        var hasAmbiguous = false;
        var hasNumber = false;

        foreach (var value in values.Select(Strip).Where(value => value.Length > 0))
        {
            if (!IsNumberText(value))
                continue;
            // "00123" koddur, sayı değildir
            if (value.Length > 1 && value[0] == '0' && char.IsAsciiDigit(value[1]))
                return null;

            hasNumber = true;
            var lastComma = value.LastIndexOf(',');
            var lastDot = value.LastIndexOf('.');
            if (lastComma < 0 && lastDot < 0)
                continue;

            var separator = lastComma > lastDot ? ',' : '.';
            var other = separator == ',' ? '.' : ',';
            var isRepeated = value.IndexOf(separator) != value.LastIndexOf(separator);
            var found = value.Contains(other) ? separator
                : isRepeated ? other
                : value.Length - value.LastIndexOf(separator) - 1 != 3 ? separator
                : (char?)null;
            if (found is null)
                hasAmbiguous = true;
            else if (decimalSeparator is { } known && known != found)
                return null;
            else
                decimalSeparator = found;
        }

        return hasAmbiguous && decimalSeparator is null ? null : hasNumber ? decimalSeparator ?? ',' : null;
    }

    public static decimal? Parse(string value, char? decimalSeparator)
    {
        var text = Strip(value);
        if (decimalSeparator is not { } separator || !IsNumberText(text))
            return null;

        var normalized = text.Replace(separator == ',' ? "." : ",", string.Empty).Replace(separator, '.');
        return decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static string Strip(string value)
    {
        var text = value.Trim();
        foreach (var mark in CurrencyMarks)
        {
            if (text.EndsWith(mark, StringComparison.OrdinalIgnoreCase))
                text = text[..^mark.Length].TrimEnd();
            else if (text.StartsWith(mark, StringComparison.OrdinalIgnoreCase))
                text = text[mark.Length..].TrimStart();
        }
        return text;
    }

    private static bool IsNumberText(string value)
    {
        var digits = value.StartsWith('-') ? value[1..] : value;
        return digits.Length > 0 && char.IsAsciiDigit(digits[0]) && char.IsAsciiDigit(digits[^1])
            && digits.All(character => char.IsAsciiDigit(character) || character is '.' or ',');
    }
}

/// <summary>Düz metin; UTF-8 değilse Türkçe Windows kodlaması (1254) sayılır.</summary>
internal static class TextFileReader
{
    private static readonly Encoding TurkishWindows = CodePagesEncodingProvider.Instance.GetEncoding(1254)!;

    public static AiChatFileText Read(byte[] content) => AiChatFileText.FromLines(Decode(content).Split('\n'));

    internal static string Decode(byte[] content)
    {
        // Dosyanın başındaki işaret (BOM) kodlamayı söyler
        if (content.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            return Encoding.UTF8.GetString(content.AsSpan(Encoding.UTF8.Preamble.Length));
        if (content.AsSpan().StartsWith(Encoding.Unicode.Preamble))
            return Encoding.Unicode.GetString(content.AsSpan(Encoding.Unicode.Preamble.Length));
        if (content.AsSpan().StartsWith(Encoding.BigEndianUnicode.Preamble))
            return Encoding.BigEndianUnicode.GetString(content.AsSpan(Encoding.BigEndianUnicode.Preamble.Length));

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return TurkishWindows.GetString(content);
        }
    }
}

/// <summary>.xlsx ve .docx sıkıştırılmış pakettir; küçük dosya açılınca belleği doldurabilir.</summary>
internal static class ZipSizeGuard
{
    private const long MaxUncompressedBytes = 50L * 1024 * 1024;

    public static void EnsureReasonable(byte[] content)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        if (archive.Entries.Sum(entry => entry.Length) > MaxUncompressedBytes)
            throw new InvalidDataException("Dosya açılınca çok büyük.");
    }
}
