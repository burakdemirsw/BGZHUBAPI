using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Cevaptaki tablonun grafiğini hazırlar: bir ad ya da tarih kolonu ve en az bir sayı kolonu varsa. Ekrandaki tablo ilk
/// kayıtlardır, grafik sonucun tamamından kurulur. Grafiğe uymayan tabloda <c>null</c>.
/// </summary>
internal static partial class AiChatChartBuilder
{
    internal const string Line = "line";
    internal const string Column = "column";
    internal const string Bar = "bar";

    internal const string Instruction =
        "GRAFİK: Ekran, adı ya da tarihi tekrar etmeyen satırlardan oluşan tabloyu (ör. günlere, kanallara ya da ürünlere göre toplam) grafik olarak da çizer. " +
        "Kullanıcı grafik isterse veriyi böyle bir tablo getiren araçla, gerekirse yeniden getir; grafik çizemediğini söyleme, metinle ya da karakterlerle grafik çizme.";

    private const int MinPoints = 2;
    private const int MaxSeries = 3;
    private const int MaxBars = 15;
    private const int MaxTimePoints = 92;
    private const int MinPointsToOpen = 5;
    private const string EmptyLabel = "Belirtilmemiş";
    private const string DayFormat = "dd.MM.yyyy";
    private const string MonthFormat = "yyyy-MM";

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm:ss", DayFormat];

    /// <summary>Kullanıcı grafik istedi mi ("grafik olarak göster", "grafiğe dök").</summary>
    internal static bool IsRequested(string? message) => message is not null && ChartWord().IsMatch(message);

    /// <summary>Grafik istendiyse ya da zaman içindeki değişimse cevap tablo yerine grafikle açılır.</summary>
    internal static AiChatTableData Open(AiChatTableData table, bool isRequested)
        => table.Chart is { } chart && (isRequested || (chart.Kind == Line && chart.Labels.Count >= MinPointsToOpen))
            ? table with { Chart = chart with { IsOpen = true } }
            : table;

    /// <summary>Özel raporun grafiği; yalnız tek kolona göre gruplanan raporda.</summary>
    /// <param name="isPartial">Kaynağın tamamı okunamadı.</param>
    internal static AiChatChartData? Build(ExportSheet sheet, AiReportDefinition definition, bool isPartial)
    {
        if (definition.GroupBy is not [var group] || sheet.Columns.Count < 2)
            return null;

        var labels = sheet.Rows.Select(row => row[0]).ToList();
        var series = sheet.Columns
            .Select((column, index) => (column, index))
            .Skip(1)
            .Where(item => item.column.Kind is ExportValueKind.Number or ExportValueKind.Money)
            .Take(MaxSeries)
            .Select(item => new AiChatChartSeries(item.column.Header, [.. sheet.Rows.Select(row => row[item.index] as decimal?)]))
            .ToList();

        if (ReadPeriods(labels, group.DateUnit) is not { } periods)
            return CreateBars([.. labels.Select(label => ToLabel(label?.ToString()))], series, sheet.Rows.Count);

        // Kaydı olmayan gün raporda satır değildir; çizgi üzerinden atlamasın diye eklenir. Adet ve toplam sıfır, ortalama boştur;
        // satırı sınırlanan ya da eksik okunan raporda da boştur, o günün kaydı olabilir.
        var isCut = isPartial || sheet.Rows.Count >= definition.Limit;
        var isZeroWhenEmpty = !isCut && definition.Measures.TrueForAll(measure =>
            measure.Function is AiReportFunctions.Count or AiReportFunctions.CountDistinct or AiReportFunctions.Sum);
        return CreateLine(periods, series, group.DateUnit, isZeroWhenEmpty ? 0m : null);
    }

    /// <summary>Liste ve ERP sorgusu sonucunun grafiği.</summary>
    internal static AiChatChartData? Build(JsonElement items, int totalCount)
    {
        var rows = items.EnumerateArray().ToList();
        if (rows.Count < MinPoints || !rows.TrueForAll(row => row.ValueKind == JsonValueKind.Object))
            return null;

        var columns = rows[0].EnumerateObject().Select(property => property.Name).ToList();
        var series = columns
            .Where(column => !CodeColumn().IsMatch(column) && IsNumeric(rows, column))
            .Take(MaxSeries)
            .Select(column => new AiChatChartSeries(column, rows.ConvertAll(row => ReadNumber(row, column))))
            .ToList();

        // Kod yerine ad gösterilir; ad tekrar ediyorsa ya da yoksa koda düşülür
        var labelColumn = columns
            .Where(column => IsText(rows, column))
            .OrderBy(column => CodeColumn().IsMatch(column))
            .FirstOrDefault(column => IsDistinct(rows.Select(row => ToLabel(ReadText(row, column)))));
        if (labelColumn is null)
            return null;

        var labels = rows.ConvertAll(row => ToLabel(ReadText(row, labelColumn)));
        var dates = labels.ConvertAll(ParseDate);
        if (dates.Contains(null))
            return CreateBars(labels, series, Math.Max(totalCount, rows.Count));

        if (rows.Count > MaxTimePoints || series.Count == 0)
            return null;

        // Eksik günün sıfır mı bilinmeyen mi olduğu belli değildir: çizgi yerine sütun
        var order = Enumerable.Range(0, rows.Count).OrderBy(index => dates[index]).ToList();
        return new AiChatChartData(
            Column,
            order.ConvertAll(index => dates[index]!.Value.ToString(DayFormat, CultureInfo.InvariantCulture)),
            series.ConvertAll(item => item with { Values = order.ConvertAll(index => item.Values[index]) }),
            rows.Count);
    }

    private static AiChatChartData? CreateBars(List<string> labels, List<AiChatChartSeries> series, int totalCount)
        => labels.Count < MinPoints || series.Count == 0 || !IsDistinct(labels)
            ? null
            : new AiChatChartData(
                Bar,
                labels.Take(MaxBars).ToList(),
                series.ConvertAll(item => item with { Values = item.Values.Take(MaxBars).ToList() }),
                totalCount);

    private static AiChatChartData? CreateLine(List<DateTime> periods, List<AiChatChartSeries> series, string? dateUnit, decimal? emptyValue)
    {
        if (periods.Count < MinPoints || series.Count == 0 || periods.Distinct().Count() != periods.Count)
            return null;

        var rowByPeriod = periods.Select((period, index) => (period, index)).ToDictionary(item => item.period, item => item.index);
        var last = periods.Max();
        var timeline = new List<DateTime>();
        for (var period = periods.Min(); period <= last; period = Next(period, dateUnit))
        {
            if (timeline.Count == MaxTimePoints)
                return null;
            timeline.Add(period);
        }

        return new AiChatChartData(
            Line,
            timeline.ConvertAll(period => period.ToString(dateUnit == AiReportDateUnits.Month ? MonthFormat : DayFormat, CultureInfo.InvariantCulture)),
            series.ConvertAll(item => item with
            {
                Values = timeline.ConvertAll(period => rowByPeriod.TryGetValue(period, out var index) ? item.Values[index] : emptyValue)
            }),
            timeline.Count);
    }

    private static DateTime Next(DateTime period, string? dateUnit) => dateUnit switch
    {
        AiReportDateUnits.Month => period.AddMonths(1),
        AiReportDateUnits.Week => period.AddDays(7),
        _ => period.AddDays(1)
    };

    /// <summary>Satırların dönemleri; kolon tarih değilse ya da tarihi olmayan satır varsa null.</summary>
    private static List<DateTime>? ReadPeriods(List<object?> labels, string? dateUnit)
    {
        var periods = labels
            .Select(label => label switch
            {
                DateTime date => date.Date,
                string month when dateUnit == AiReportDateUnits.Month
                    && DateTime.TryParseExact(month, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) => date,
                _ => (DateTime?)null
            })
            .ToList();

        return periods.Count == 0 || periods.Contains(null) ? null : periods.ConvertAll(period => period!.Value);
    }

    private static DateTime? ParseDate(string text)
        => DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date.Date : null;

    private static bool IsNumeric(List<JsonElement> rows, string column)
        => HasOnly(rows, column, JsonValueKind.Number);

    private static bool IsText(List<JsonElement> rows, string column)
        => HasOnly(rows, column, JsonValueKind.String);

    private static bool HasOnly(List<JsonElement> rows, string column, JsonValueKind kind)
    {
        var kinds = rows
            .Select(row => row.TryGetProperty(column, out var value) ? value.ValueKind : JsonValueKind.Null)
            .Where(valueKind => valueKind != JsonValueKind.Null)
            .ToList();
        return kinds.Count > 0 && kinds.TrueForAll(valueKind => valueKind == kind);
    }

    private static decimal? ReadNumber(JsonElement row, string column)
        => row.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) ? number : null;

    private static string? ReadText(JsonElement row, string column)
        => row.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string ToLabel(string? text) => string.IsNullOrWhiteSpace(text) ? EmptyLabel : text.Trim();

    private static bool IsDistinct(IEnumerable<string> labels)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return labels.All(seen.Add);
    }

    /// <summary>Kelime başında aranır: "fotograf" grafik değildir.</summary>
    [GeneratedRegex(@"\bgraf", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChartWord();

    /// <summary>Sayı gibi görünse de ölçü olmayan kolonlar (OrderId, Sipariş No, ItemCode, Barkod).</summary>
    [GeneratedRegex(@"(?:(?:^|[\s_])(?i:id|no|kod|kodu|code|barkod|barcode|number|numarası|telefon|phone)|Id|ID|No|Kod|Kodu|Code|Barkod|Barcode|Number|Phone)$", RegexOptions.CultureInvariant)]
    private static partial Regex CodeColumn();
}
