#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

/// <summary>Dosyadan çıkarılan metin; satır satır okunur.</summary>
/// <param name="Lines">Dosyanın satırları; tabloda hücreler <c> | </c> ile ayrılır.</param>
/// <param name="Tables">Excel ve CSV sayfaları; diğer dosyalarda boş.</param>
/// <param name="PageCount">PDF'te sayfa, Excel'de çalışma sayfası sayısı; diğerlerinde null.</param>
/// <param name="IsTruncated">Dosya çok uzun olduğu için sonu okunmadı.</param>
internal sealed record AiChatFileText(
    IReadOnlyList<string> Lines, IReadOnlyList<AiChatFileTable> Tables, int? PageCount = null, bool IsTruncated = false)
{
    private const int MaxLines = 100_000;
    private const int MaxLineLength = 1_000;

    private static readonly string[] TotalRowLabels = ["toplam", "genel toplam", "ara toplam", "total", "grand total", "subtotal"];

    /// <summary>Düz metinden: uzun satırlar bölünür, art arda boş satırlar teke iner.</summary>
    public static AiChatFileText FromLines(IEnumerable<string> lines, int? pageCount = null, bool isTruncated = false)
    {
        var result = new List<string>();
        foreach (var line in lines.SelectMany(Wrap))
        {
            if (line.Length == 0 && (result.Count == 0 || result[^1].Length == 0))
                continue;
            if (result.Count == MaxLines)
                return new AiChatFileText(result, [], pageCount, IsTruncated: true);
            result.Add(line);
        }

        while (result.Count > 0 && result[^1].Length == 0)
            result.RemoveAt(result.Count - 1);
        return new AiChatFileText(result, [], pageCount, isTruncated);
    }

    /// <summary>Tablolardan: her tablo başlık satırıyla başlar, altında ilk satırı (kolon adları) ve kayıtları gelir.</summary>
    /// <param name="pageCount">Çalışma sayfası sayısı; CSV'de null.</param>
    public static AiChatFileText FromTables(IEnumerable<AiChatFileTableSource> sources, int? pageCount)
    {
        var lines = new List<string>();
        var tables = new List<AiChatFileTable>();
        foreach (var source in sources)
        {
            if (lines.Count >= MaxLines)
                return new AiChatFileText(lines, tables, pageCount, IsTruncated: true);

            lines.Add($"=== {source.Title} ===");
            var headerLine = lines.Count;
            var numbers = new List<decimal?[]>();
            string[]? columns = null;
            var isTruncated = false;

            foreach (var row in source.Rows)
            {
                if (lines.Count >= MaxLines)
                {
                    isTruncated = true;
                    break;
                }

                lines.Add(string.Join(" | ", row.Cells.Select(cell => Clean(cell.Text))));
                if (columns is null)
                    columns = row.Cells.Select(cell => Clean(cell.Text)).ToArray();
                else
                    numbers.Add(IsTotalRow(row) ? [] : row.Cells.Select(cell => cell.Number).ToArray());
            }

            tables.Add(new AiChatFileTable(source.Title, columns ?? [], headerLine, numbers));
            if (isTruncated)
                return new AiChatFileText(lines, tables, pageCount, IsTruncated: true);
        }

        return new AiChatFileText(lines, tables, pageCount);
    }

    /// <summary>Dosyanın kendi toplam satırı; özete katılırsa toplam iki katına çıkar.</summary>
    private static bool IsTotalRow(AiChatFileRow row)
    {
        var label = row.Cells.Select(cell => cell.Text?.Trim().TrimEnd(':').TrimEnd()).FirstOrDefault(text => !string.IsNullOrEmpty(text));
        return label is not null && TotalRowLabels.Contains(label, StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> Wrap(string line)
    {
        var text = Clean(line);
        if (text.Length <= MaxLineLength)
            return [text];

        return Enumerable.Range(0, (text.Length + MaxLineLength - 1) / MaxLineLength)
            .Select(index => text.Substring(index * MaxLineLength, Math.Min(MaxLineLength, text.Length - index * MaxLineLength)));
    }

    /// <summary>Denetim karakterlerini atar, hücre içindeki satır sonunu boşluğa çevirir.</summary>
    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        if (!value.Any(char.IsControl))
            return value.Trim();

        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (!char.IsControl(character))
                builder.Append(character);
            else if (character is '\n' or '\r' or '\t' && builder.Length > 0 && builder[^1] != ' ')
                builder.Append(' ');
        }
        return builder.ToString().Trim();
    }
}

/// <summary>Excel sayfası ya da CSV; ilk satırı kolon adlarıdır.</summary>
internal sealed record AiChatFileTableSource(string Title, IEnumerable<AiChatFileRow> Rows);

internal sealed record AiChatFileRow(IReadOnlyList<AiChatFileCell> Cells);

/// <param name="Number">Hücre sayıysa değeri.</param>
internal readonly record struct AiChatFileCell(string? Text, decimal? Number = null);

/// <summary>
/// Metindeki tablo. Sayı kolonlarının toplamını kod hesaplar: model yüzlerce satırı toplarken yanılır.
/// </summary>
/// <param name="HeaderLine">Kolon adlarının satırı (0'dan).</param>
/// <param name="Numbers">Kayıtların sayı değerleri (toplam satırında boş); ilk kayıt <paramref name="HeaderLine"/> + 1. satırdadır.</param>
internal sealed record AiChatFileTable(string Title, IReadOnlyList<string> Columns, int HeaderLine, IReadOnlyList<decimal?[]> Numbers)
{
    private const int MaxSummaryColumns = 20;

    // Barkod, telefon ve uzun numaralar toplanmaz
    private const decimal MaxSummableValue = 10_000_000_000m;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public int FirstRecordLine => HeaderLine + 1;
    public int EndLine => FirstRecordLine + Numbers.Count;

    /// <summary>Verilen kayıtların sayı kolonlarının özeti; sayı kolonu yoksa null.</summary>
    /// <param name="recordIndexes">Özetlenecek kayıtlar (0'dan); null ise hepsi.</param>
    public string? Summarize(IReadOnlyCollection<int>? recordIndexes = null)
    {
        var records = recordIndexes is null ? Numbers : recordIndexes.Select(index => Numbers[index]).ToList();
        if (records.Count < 2)
            return null;

        var parts = Columns
            .Select((name, index) => SummarizeColumn(name.Length > 0 ? name : $"{index + 1}. kolon", records
                .Select(record => index < record.Length ? record[index] : null)
                .OfType<decimal>()
                .ToList(), records.Count))
            .OfType<string>()
            .Take(MaxSummaryColumns)
            .ToList();
        return parts.Count == 0 ? null : string.Join("; ", parts);
    }

    private static string? SummarizeColumn(string name, List<decimal> values, int recordCount)
    {
        // Yarısından azı sayı olan kolon (ör. not kolonundaki tek sayı) özetlenmez
        if (values.Count < 2 || values.Count * 2 < recordCount || values.Exists(value => Math.Abs(value) >= MaxSummableValue))
            return null;

        var sum = values.Sum();
        return $"{name}: toplam {Format(sum)}, ortalama {Format(sum / values.Count)}, en küçük {Format(values.Min())}, en büyük {Format(values.Max())} ({values.Count} sayı)";
    }

    private static string Format(decimal value) => value.ToString("#,##0.##", Turkish);
}
