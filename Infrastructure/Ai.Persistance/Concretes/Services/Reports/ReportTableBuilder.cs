using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ai.Application.DTOs.Report;
using Ai.Persistance.Concretes.Services.AiChatServices.Export;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Raporun kaynaklarından biri: listenin adı ve tabloya çevrilmiş kayıtları.</summary>
/// <param name="KnownHeaders">Listenin türünde bulunabilecek kolonlar; dönemde hiç dolmayan kolon tabloda yer almaz.</param>
internal sealed record ReportSourceSheet(string Title, ExportSheet Sheet, IReadOnlyCollection<string> KnownHeaders)
{
    /// <summary>Tarifteki kaynağın kısa adı (<see cref="AiReportSource.Key"/>); verilmediyse null.</summary>
    public string? Key { get; init; }
}

/// <param name="Totals">Genel toplam (kolonlarla aynı sırada); gruplama ve toplama yoksa null.</param>
internal sealed record ReportTable(ExportSheet Sheet, object?[]? Totals);

/// <summary>Kaynakları birleştirir; satırları tarife göre süzer, gruplar, toplar, sıralar.</summary>
internal static class ReportTableBuilder
{
    internal const string SourceHeader = "Kaynak";

    private const string TotalLabel = "Genel Toplam";
    private const int MaxListedValues = 25;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly StringComparer HeaderComparer = StringComparer.Create(Turkish, ignoreCase: true);
    private static readonly StringComparer KeyComparer = StringComparer.OrdinalIgnoreCase;
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd.MM.yyyy", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm", "dd.MM.yyyy HH:mm"];

    private sealed record Field(string Header, ExportValueKind Kind, Func<object?[], object?> Read);

    /// <param name="isStrict">
    /// Rapor hazırlanırken bilinmeyen kolon hatadır. Kayıtlı rapor çalışırken değildir: kolon o dönemde hiç dolmamış
    /// olabilir, boş sayılır.
    /// </param>
    /// <exception cref="ReportDefinitionException">Tarif bu tabloya uygulanamıyor.</exception>
    internal static ReportTable Build(IReadOnlyList<ReportSourceSheet> sources, AiReportDefinition definition, bool isStrict)
    {
        // Bağlantıda anılan kaynak ana tabloya girmez; ana tabloyu süzer ya da ona kolon ekler.
        var linked = definition.Links.Select(link => link.Source).ToHashSet(KeyComparer);
        var mainSources = sources.Where(item => item.Key is null || !linked.Contains(item.Key)).ToList();

        var source = Merge(mainSources);
        var knownHeaders = mainSources.SelectMany(item => item.KnownHeaders).ToList();
        foreach (var link in definition.Links)
        {
            var side = sources.FirstOrDefault(item => KeyComparer.Equals(item.Key, link.Source))
                ?? throw new ReportDefinitionException($"links.source bir kaynağın key'i olmalı: \"{link.Source}\" yok.");
            source = ApplyLink(source, knownHeaders, side, link, isStrict);
        }

        var resolver = new FieldResolver(source, knownHeaders, isStrict);

        if (isStrict)
            EnsureFilterValuesExist(resolver, source.Rows, definition.Filters);

        var filters = definition.Filters.ConvertAll(filter => BuildFilter(resolver, filter));
        var rows = source.Rows.Where(row => filters.TrueForAll(filter => filter(row))).ToList();

        var table = definition.GroupBy.Count > 0 || definition.Measures.Count > 0
            ? Group(resolver, rows, definition)
            : Select(source, resolver, rows, definition);

        return Arrange(table, definition, source.RecordCount, isStrict);
    }

    // ── Birleştirme ──

    private static ExportSheet Merge(IReadOnlyList<ReportSourceSheet> sources)
    {
        var columns = new List<ExportSheetColumn> { new(SourceHeader, ExportValueKind.Text) };
        foreach (var column in sources.SelectMany(source => source.Sheet.Columns))
        {
            var index = columns.FindIndex(existing => HeaderComparer.Equals(existing.Header, column.Header));
            if (index < 0)
                columns.Add(column);
            else if (columns[index].Kind != column.Kind)
                columns[index] = columns[index] with { Kind = MergeKind(columns[index].Kind, column.Kind) };
        }

        var rows = new List<object?[]>();
        foreach (var source in sources)
        {
            var targets = source.Sheet.Columns
                .Select(column => columns.FindIndex(existing => HeaderComparer.Equals(existing.Header, column.Header)))
                .ToArray();

            foreach (var row in source.Sheet.Rows)
            {
                var merged = new object?[columns.Count];
                merged[0] = source.Title;
                for (var index = 0; index < targets.Length; index++)
                    merged[targets[index]] ??= columns[targets[index]].Kind == ExportValueKind.Text ? ToText(row[index]) : row[index];

                rows.Add(merged);
            }
        }

        return new ExportSheet(columns, rows, sources.Sum(source => source.Sheet.RecordCount));
    }

    // ── Kaynaklar arası bağlantı ──

    /// <summary>
    /// Ana tablonun satırlarını kaynaktaki kayıtlarla eşleştirir (değerler boşluk ve büyük / küçük harf farkı gözetilmeden aynı).
    /// Eklenen kolonlar <paramref name="knownHeaders"/>'a da yazılır; sonraki bağlantı ve süzgeç onları kullanabilir.
    /// </summary>
    private static ExportSheet ApplyLink(ExportSheet main, List<string> knownHeaders, ReportSourceSheet side, AiReportLink link, bool isStrict)
    {
        var mainField = new FieldResolver(main, knownHeaders, isStrict).Find(link.Column);
        var sideResolver = new FieldResolver(side.Sheet, side.KnownHeaders, isStrict, side.Key);
        var sideField = sideResolver.Find(link.SourceColumn ?? link.Column);

        var matches = new Dictionary<string, object?[]>(HeaderComparer);
        foreach (var row in side.Sheet.Rows)
        {
            if (MatchKey(sideField.Read(row)) is { } key)
                matches.TryAdd(key, row);
        }

        var added = (link.Columns ?? []).ConvertAll(column => sideResolver.Find(column));
        var columns = main.Columns
            .Concat(added.Select(field => new ExportSheetColumn($"{side.Key} {field.Header}", field.Kind)))
            .ToList();

        var rows = new List<object?[]>();
        foreach (var row in main.Rows)
        {
            var match = MatchKey(mainField.Read(row)) is { } key ? matches.GetValueOrDefault(key) : null;
            var isKept = link.Keep switch
            {
                AiReportLinkKeeps.Unmatched => match is null,
                AiReportLinkKeeps.Matched => match is not null,
                _ => true
            };

            if (isKept)
                rows.Add(added.Count == 0 ? row : [.. row, .. added.Select(field => match is null ? null : field.Read(match))]);
        }

        knownHeaders.AddRange(columns.Skip(main.Columns.Count).Select(column => column.Header));
        return new ExportSheet(columns, rows, main.RecordCount);
    }

    private static string? MatchKey(object? value) => ToText(value)?.Trim() is { Length: > 0 } text ? text : null;

    /// <summary>Kolonun dolu değerleri, ilk geçtiği sırayla ve bir kez ("her değer için" adımı).</summary>
    internal static List<string> ReadValues(ReportSourceSheet source, string column, bool isStrict)
    {
        var field = new FieldResolver(source.Sheet, source.KnownHeaders, isStrict, source.Key).Find(column);
        return source.Sheet.Rows.Select(row => MatchKey(field.Read(row))).OfType<string>().Distinct(HeaderComparer).ToList();
    }

    /// <summary>Aynı aracın değer başına sonuçlarını tek tabloda toplar; ilk kolon aranan değerdir. Sonuç yoksa yalnız o kolon.</summary>
    internal static ExportSheet Stack(IReadOnlyList<(string Value, ExportSheet Sheet)> parts, string valueHeader)
    {
        var columns = new List<ExportSheetColumn> { new(valueHeader, ExportValueKind.Text) };
        foreach (var column in parts.SelectMany(part => part.Sheet.Columns))
        {
            var index = columns.FindIndex(existing => HeaderComparer.Equals(existing.Header, column.Header));
            if (index < 0)
                columns.Add(column);
            else if (index > 0 && columns[index].Kind != column.Kind)
                columns[index] = columns[index] with { Kind = MergeKind(columns[index].Kind, column.Kind) };
        }

        var rows = new List<object?[]>();
        foreach (var (value, sheet) in parts)
        {
            var targets = sheet.Columns
                .Select(column => columns.FindIndex(1, existing => HeaderComparer.Equals(existing.Header, column.Header)))
                .ToArray();

            foreach (var row in sheet.Rows)
            {
                var stacked = new object?[columns.Count];
                stacked[0] = value;
                for (var index = 0; index < targets.Length; index++)
                {
                    if (targets[index] > 0)
                        stacked[targets[index]] ??= columns[targets[index]].Kind == ExportValueKind.Text ? ToText(row[index]) : row[index];
                }

                rows.Add(stacked);
            }
        }

        return new ExportSheet(columns, rows, parts.Sum(part => part.Sheet.RecordCount));
    }

    /// <summary>Adet ile tutar birleşince tutar; başka karışımlar (ör. sayı ile metin) metin olur.</summary>
    private static ExportValueKind MergeKind(ExportValueKind first, ExportValueKind second)
        => IsNumeric(first) && IsNumeric(second) ? ExportValueKind.Money : ExportValueKind.Text;

    // ── Süzme ──

    /// <summary>
    /// Metin kolonunda hiç geçmeyen değer sessizce hiçbir şeyi süzmez ("İptal" yerine "İptal Edildi"); var olan değerler
    /// söylenir ki tarif düzeltilebilsin.
    /// </summary>
    private static void EnsureFilterValuesExist(FieldResolver resolver, IReadOnlyList<object?[]> rows, List<AiReportFilter> filters)
    {
        foreach (var filter in filters.Where(filter => filter.Operator is AiReportOperators.Equal or AiReportOperators.NotEqual && filter.Value is not null))
        {
            var field = resolver.Find(filter.Column);
            if (field.Kind != ExportValueKind.Text)
                continue;

            var values = rows.Select(row => ToText(field.Read(row))).OfType<string>().Distinct(HeaderComparer).ToList();
            if (values.Count > 0 && !values.Contains(filter.Value!.Trim(), HeaderComparer))
                throw new ReportDefinitionException($"\"{field.Header}\" kolonunda \"{filter.Value}\" değeri yok. Değerler: {string.Join(", ", values.Take(MaxListedValues))}");
        }
    }

    private static Predicate<object?[]> BuildFilter(FieldResolver resolver, AiReportFilter filter)
    {
        var field = resolver.Find(filter.Column);
        if (filter.ValueColumn is { } valueColumn)
            return BuildColumnFilter(field, resolver.Find(valueColumn), filter.Operator);

        switch (filter.Operator)
        {
            case AiReportOperators.Empty:
                return row => field.Read(row) is null;
            case AiReportOperators.NotEmpty:
                return row => field.Read(row) is not null;
            case AiReportOperators.Contains:
                return row => Contains(ToText(field.Read(row)), filter.Value);
        }

        var expected = ParseValue(field, filter.Value);
        // Yalnız gün verilen süzgeçte saat dikkate alınmaz: "= 12.12.2026" o günün bütün kayıtlarıdır.
        var ignoresTime = expected is DateTime { TimeOfDay.Ticks: 0 };

        return row =>
        {
            var value = field.Read(row);
            if (value is null)
                return filter.Operator == AiReportOperators.NotEqual;

            var order = Compare(ignoresTime && value is DateTime date ? date.Date : value, expected);
            return filter.Operator switch
            {
                AiReportOperators.Equal => order == 0,
                AiReportOperators.NotEqual => order != 0,
                AiReportOperators.Greater => order > 0,
                AiReportOperators.GreaterOrEqual => order >= 0,
                AiReportOperators.Less => order < 0,
                AiReportOperators.LessOrEqual => order <= 0,
                _ => throw new ReportDefinitionException($"Süzgeç işlemi tanınmıyor: {filter.Operator}")
            };
        };
    }

    /// <summary>Satırın iki kolonunu karşılaştırır (ör. Trendyol stoğu, Ticimax stoğundan farklı); iki boş değer eşittir.</summary>
    private static Predicate<object?[]> BuildColumnFilter(Field field, Field other, string @operator)
        => row =>
        {
            var (value, expected) = (field.Read(row), other.Read(row));
            if (value is null || expected is null)
            {
                var isEqual = value is null && expected is null;
                return @operator switch
                {
                    AiReportOperators.Equal => isEqual,
                    AiReportOperators.NotEqual => !isEqual,
                    _ => false
                };
            }

            var order = Compare(value, expected);
            return @operator switch
            {
                AiReportOperators.Equal => order == 0,
                AiReportOperators.NotEqual => order != 0,
                AiReportOperators.Greater => order > 0,
                AiReportOperators.GreaterOrEqual => order >= 0,
                AiReportOperators.Less => order < 0,
                AiReportOperators.LessOrEqual => order <= 0,
                _ => throw new ReportDefinitionException($"Kolon karşılaştırmasında işlem kullanılamaz: {@operator}")
            };
        };

    private static object ParseValue(Field field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ReportDefinitionException($"\"{field.Header}\" süzgecinin değeri boş; boş kayıtlar için empty / not_empty kullanılır.");

        var text = value.Trim();
        switch (field.Kind)
        {
            case ExportValueKind.Number or ExportValueKind.Money:
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
                    ? number
                    : throw new ReportDefinitionException($"\"{field.Header}\" sayıdır; \"{text}\" sayı değil (ondalık ayıracı nokta olmalı).");
            case ExportValueKind.Date:
                return DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    ? date
                    : throw new ReportDefinitionException($"\"{field.Header}\" tarihtir; değer yyyy-MM-dd biçiminde olmalı.");
            default:
                return text;
        }
    }

    private static bool Contains(string? text, string? value)
        => text is not null && value is not null && Turkish.CompareInfo.IndexOf(text, value.Trim(), CompareOptions.IgnoreCase) >= 0;

    // ── Gruplama ──

    private static ReportTable Group(FieldResolver resolver, List<object?[]> rows, AiReportDefinition definition)
    {
        var groups = definition.GroupBy.ConvertAll(group => BuildGroupField(resolver, group));
        var measures = definition.Measures.Count > 0
            ? definition.Measures.ConvertAll(measure => BuildMeasure(resolver, measure))
            : [BuildMeasure(resolver, new AiReportMeasure(AiReportFunctions.Count))];

        var columns = groups.Select(group => new ExportSheetColumn(group.Header, group.Kind))
            .Concat(measures.Select(measure => measure.Column))
            .ToList();

        if (columns.Select(column => column.Header).Distinct(HeaderComparer).Count() != columns.Count)
            throw new ReportDefinitionException("Sonuç kolonlarının başlıkları farklı olmalı; ölçülere ayrı başlık verin.");

        if (groups.Count == 0)
            return new ReportTable(new ExportSheet(columns, [[.. measures.Select(measure => measure.Calculate(rows))]], rows.Count), Totals: null);

        var grouped = rows
            .GroupBy(row => new GroupKey([.. groups.Select(group => group.Read(row))]))
            .Select(group => group.Key.Values.Concat(measures.Select(measure => measure.Calculate([.. group]))).ToArray())
            .ToList();

        var totals = new object?[columns.Count];
        totals[0] = TotalLabel;
        for (var index = 0; index < measures.Count; index++)
            totals[groups.Count + index] = measures[index].Calculate(rows);

        return new ReportTable(new ExportSheet(columns, grouped, rows.Count), totals);
    }

    private static Field BuildGroupField(FieldResolver resolver, AiReportGroup group)
    {
        var field = resolver.Find(group.Column);
        if (field.Kind != ExportValueKind.Date)
            return field;

        // Ay metin yazılır (2026-12): tarih biçimi ayın birini gösterirdi.
        return group.DateUnit switch
        {
            AiReportDateUnits.Month => new Field($"{field.Header} (Ay)", ExportValueKind.Text,
                row => field.Read(row) is DateTime date ? date.ToString("yyyy-MM", CultureInfo.InvariantCulture) : null),
            AiReportDateUnits.Week => new Field($"{field.Header} (Hafta)", ExportValueKind.Date,
                row => field.Read(row) is DateTime date ? date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7)) : null),
            _ => new Field($"{field.Header} (Gün)", ExportValueKind.Date, row => field.Read(row) is DateTime date ? date.Date : null)
        };
    }

    private sealed record Measure(ExportSheetColumn Column, Func<List<object?[]>, object?> Calculate);

    private static Measure BuildMeasure(FieldResolver resolver, AiReportMeasure measure)
    {
        if (measure.Function == AiReportFunctions.Count)
            return new Measure(new ExportSheetColumn(measure.Title ?? "Kayıt Adedi", ExportValueKind.Number), rows => (decimal)rows.Count);

        var field = resolver.Find(measure.Column
            ?? throw new ReportDefinitionException($"{measure.Function} için kolon yazılmalı."), isMeasure: measure.Function != AiReportFunctions.CountDistinct);

        if (measure.Function == AiReportFunctions.CountDistinct)
        {
            return new Measure(new ExportSheetColumn(measure.Title ?? $"{field.Header} Sayısı", ExportValueKind.Number),
                rows => (decimal)rows.Select(field.Read).Where(value => value is not null).Distinct().Count());
        }

        var isDateRange = field.Kind == ExportValueKind.Date && measure.Function is AiReportFunctions.Min or AiReportFunctions.Max;
        if (!IsNumeric(field.Kind) && !isDateRange)
            throw new ReportDefinitionException($"\"{field.Header}\" sayı kolonu değil; {measure.Function} uygulanamaz. Adet için count ya da count_distinct kullanın.");

        return measure.Function switch
        {
            AiReportFunctions.Sum => new Measure(new(measure.Title ?? $"Toplam {field.Header}", field.Kind), rows => Numbers(field, rows).Sum()),
            AiReportFunctions.Average => new Measure(new(measure.Title ?? $"Ortalama {field.Header}", ExportValueKind.Money),
                rows => Numbers(field, rows).ToList() is { Count: > 0 } numbers ? Math.Round(numbers.Average(), 2) : null),
            AiReportFunctions.Min => new Measure(new(measure.Title ?? $"En Düşük {field.Header}", field.Kind), rows => rows.Select(field.Read).Min(ValueComparer.Instance)),
            AiReportFunctions.Max => new Measure(new(measure.Title ?? $"En Yüksek {field.Header}", field.Kind), rows => rows.Select(field.Read).Max(ValueComparer.Instance)),
            _ => throw new ReportDefinitionException($"Ölçü tanınmıyor: {measure.Function}")
        };
    }

    private static IEnumerable<decimal> Numbers(Field field, List<object?[]> rows) => rows.Select(field.Read).OfType<decimal>();

    // ── Gruplanmayan liste ──

    private static ReportTable Select(ExportSheet source, FieldResolver resolver, List<object?[]> rows, AiReportDefinition definition)
    {
        // Tek kaynakta "Kaynak" kolonu hep aynı değeri taşır; istenmedikçe yazılmaz.
        var isSingleSource = source.Rows.Select(row => row[0]).Distinct().Count() <= 1;
        var fields = definition.Columns.Count > 0
            ? definition.Columns.ConvertAll(column => resolver.Find(column)).DistinctBy(field => field.Header, HeaderComparer).ToList()
            : source.Columns.Skip(isSingleSource ? 1 : 0).Select(column => resolver.Find(column.Header)).ToList();

        return new ReportTable(
            new ExportSheet(
                [.. fields.Select(field => new ExportSheetColumn(field.Header, field.Kind))],
                rows.ConvertAll(row => fields.Select(field => field.Read(row)).ToArray()),
                rows.Count),
            Totals: null);
    }

    // ── Sıralama ve satır sınırı ──

    private static ReportTable Arrange(ReportTable table, AiReportDefinition definition, int recordCount, bool isStrict)
    {
        var (columns, rows, _) = table.Sheet;
        var sortIndex = columns.ToList().FindIndex(column => HeaderComparer.Equals(column.Header, definition.SortBy?.Trim()));
        if (sortIndex < 0 && !string.IsNullOrWhiteSpace(definition.SortBy) && isStrict)
            throw new ReportDefinitionException($"Sıralama kolonu sonuçta yok: \"{definition.SortBy}\". Sonuç kolonları: {string.Join(", ", columns.Select(column => column.Header))}");

        var descending = definition.SortDescending;
        if (sortIndex < 0 && table.Totals is not null)
        {
            // Sıra verilmediyse: tarihe göre gruplanan rapor eskiden yeniye, diğeri ilk ölçüye göre büyükten küçüğe.
            var isByDate = definition.GroupBy.Exists(group => group.DateUnit is not null);
            sortIndex = isByDate ? 0 : definition.GroupBy.Count;
            descending = !isByDate;
        }

        IEnumerable<object?[]> arranged = rows;
        if (sortIndex >= 0)
        {
            // Boş değer iki yönde de sonda kalır.
            var filledFirst = rows.OrderBy(row => row[sortIndex] is null);
            arranged = descending
                ? filledFirst.ThenByDescending(row => row[sortIndex], ValueComparer.Instance)
                : filledFirst.ThenBy(row => row[sortIndex], ValueComparer.Instance);
        }

        if (definition.Limit is { } limit)
            arranged = arranged.Take(limit);

        return table with { Sheet = new ExportSheet(columns, [.. arranged], recordCount) };
    }

    // ── Yardımcılar ──

    private static bool IsNumeric(ExportValueKind kind) => kind is ExportValueKind.Number or ExportValueKind.Money;

    private static string? ToText(object? value) => value switch
    {
        null => null,
        DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "dd.MM.yyyy" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    private static int Compare(object? first, object? second) => ValueComparer.Instance.Compare(first, second);

    /// <summary>Kolonu başlığından bulur (büyük / küçük harf fark etmez).</summary>
    /// <param name="sourceName">Bağlantıdaki kaynağın adı; bulunamayan kolonun hata mesajında yazar.</param>
    private sealed class FieldResolver(ExportSheet sheet, IEnumerable<string> knownHeaders, bool isStrict, string? sourceName = null)
    {
        private readonly HashSet<string> _knownHeaders = new(knownHeaders, HeaderComparer);

        internal Field Find(string header, bool isMeasure = false)
        {
            var name = header.Trim();
            for (var index = 0; index < sheet.Columns.Count; index++)
            {
                if (!HeaderComparer.Equals(sheet.Columns[index].Header, name))
                    continue;

                var position = index;
                return new Field(sheet.Columns[index].Header, sheet.Columns[index].Kind, row => row[position]);
            }

            if (isStrict && !_knownHeaders.Contains(name))
                throw new ReportDefinitionException($"Kolon yok: \"{name}\"{(sourceName is null ? string.Empty : $" ({sourceName} kaynağında)")}. "
                    + $"Kullanılabilen kolonlar: {string.Join(", ", sheet.Columns.Select(column => column.Header))}");

            return new Field(name, isMeasure ? ExportValueKind.Number : ExportValueKind.Text, _ => null);
        }
    }

    /// <summary>Grubun değerleri; metinler büyük / küçük harfe bakılmadan eşleşir.</summary>
    private sealed class GroupKey(object?[] values) : IEquatable<GroupKey>
    {
        internal object?[] Values { get; } = values;

        public bool Equals(GroupKey? other)
            => other is not null && Values.Zip(other.Values).All(pair => pair switch
            {
                (string first, string second) => HeaderComparer.Equals(first, second),
                var (first, second) => Equals(first, second)
            });

        public override bool Equals(object? obj) => Equals(obj as GroupKey);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            foreach (var value in Values)
                hash.Add(value is string text ? HeaderComparer.GetHashCode(text) : value?.GetHashCode() ?? 0);

            return hash.ToHashCode();
        }
    }

    private sealed class ValueComparer : IComparer<object?>
    {
        internal static readonly ValueComparer Instance = new();

        public int Compare(object? first, object? second) => (first, second) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            (_, null) => 1,
            (decimal left, decimal right) => left.CompareTo(right),
            (DateTime left, DateTime right) => left.CompareTo(right),
            _ => HeaderComparer.Compare(ToText(first), ToText(second))
        };
    }
}
