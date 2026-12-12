using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// Dönemi aracın tarih argümanlarına yazar. Sağlayıcı tek çağrıda kısa aralık kabul ediyorsa (Hepsiburada 24 saat,
/// Modanisa 7 gün) dönem o uzunlukta parçalara bölünür; sınır, aracın tipi gibi açıklamasından okunur.
/// </summary>
internal static partial class ReportDateArguments
{
    /// <summary>Kayıtlı ERP sorgusunun kendi parametrelerini taşıyan argüman (metin olarak JSON nesnesi).</summary>
    private const string NestedParametersName = "Parameters";

    private const string DateOnlyFormat = "date";
    private const string DateTimeFormat = "date-time";
    private const int DaysInShortestMonth = 28;

    private sealed record DatePair(string Start, string End, bool IsNested);

    /// <summary>Araç tarih aralığı alıyor; dönem uygulanabilir.</summary>
    internal static bool SupportsPeriod(OpenAiTool tool, string argumentsJson) => FindPair(tool, Parse(argumentsJson)) is not null;

    /// <summary>Dönemin argümanları; araç tarih almıyorsa argümanlar olduğu gibi döner.</summary>
    internal static IReadOnlyList<string> Apply(OpenAiTool tool, string argumentsJson, AiReportDateRange range)
    {
        if (FindPair(tool, Parse(argumentsJson)) is not { } pair)
            return [argumentsJson];

        return [.. Split(range, ResolveMaxDays(tool, pair)).Select(part => Write(tool, argumentsJson, pair, part))];
    }

    /// <summary>Argümanların birlikte kapsadığı günler; iki uç da yazılı değilse null.</summary>
    internal static AiReportDateRange? ReadRange(OpenAiTool tool, IReadOnlyList<string> argumentsList)
    {
        var ranges = argumentsList.Select(arguments => ReadRange(tool, arguments)).ToList();
        return ranges.Count == 0 || ranges.Exists(range => range is null)
            ? null
            : new AiReportDateRange(ranges.Min(range => range!.Start), ranges.Max(range => range!.End));
    }

    private static AiReportDateRange? ReadRange(OpenAiTool tool, string argumentsJson)
    {
        var arguments = Parse(argumentsJson);
        if (FindPair(tool, arguments) is not { } pair)
            return null;

        var target = pair.IsNested ? ReadNested(arguments) : arguments;
        return ReadDay(target, pair.Start) is { } start && ReadDay(target, pair.End) is { } end && start <= end
            ? new AiReportDateRange(start, end)
            : null;
    }

    private static string Write(OpenAiTool tool, string argumentsJson, DatePair pair, AiReportDateRange range)
    {
        var arguments = Parse(argumentsJson);
        if (pair.IsNested)
        {
            var nested = ReadNested(arguments)!;
            nested[FindKey(nested, pair.Start) ?? pair.Start] = FormatDay(range.Start);
            nested[FindKey(nested, pair.End) ?? pair.End] = FormatDay(range.End);
            arguments[FindKey(arguments, NestedParametersName)!] = nested.ToJsonString();
            return arguments.ToJsonString();
        }

        arguments[FindKey(arguments, pair.Start) ?? pair.Start] = Format(tool, pair.Start, range.Start, TimeOnly.MinValue);
        arguments[FindKey(arguments, pair.End) ?? pair.End] = Format(tool, pair.End, range.End, new TimeOnly(23, 59, 59));
        return arguments.ToJsonString();
    }

    /// <summary>
    /// Aracın başlangıç / bitiş parametreleri. Argümanlarda yazılı çift önceliklidir: Çiçeksepeti iadesinde sipariş ve
    /// iade tarihi ayrı çifttir, ikisi birlikte gönderilemez.
    /// </summary>
    private static DatePair? FindPair(OpenAiTool tool, JsonObject arguments)
    {
        var properties = tool.Parameters?.Properties?.Keys.ToList() ?? [];
        var pairs = FindPairs(properties).ToList();
        if (pairs.Count > 0)
            return pairs.Find(pair => FindKey(arguments, pair.Start) is not null) ?? pairs[0];

        var nested = properties.Contains(NestedParametersName, StringComparer.OrdinalIgnoreCase) ? ReadNested(arguments) : null;
        return nested is null ? null : FindPairs([.. nested.Select(property => property.Key)]).Select(pair => pair with { IsNested = true }).FirstOrDefault();
    }

    private static IEnumerable<DatePair> FindPairs(List<string> names)
    {
        foreach (var start in names.Where(name => StartNamePattern().IsMatch(name)))
        {
            var endName = StartWordPattern().Replace(start, match => match.Value.ToLowerInvariant() == "start" ? "end" : "bitis", 1);
            if (names.Find(name => name.Equals(endName, StringComparison.OrdinalIgnoreCase)) is { } end)
                yield return new DatePair(start, end, IsNested: false);
        }
    }

    private static int? ResolveMaxDays(OpenAiTool tool, DatePair pair)
    {
        if (pair.IsNested)
            return null;

        var description = $"{tool.Description} {FindProperty(tool, pair.End)?.Description}";
        var limits = MaxRangePattern().Matches(description)
            .Select(match => int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture) * match.Groups["unit"].Value.ToLowerInvariant() switch
            {
                "saat" => 1d / 24,
                "hafta" => 7,
                "ay" => DaysInShortestMonth,
                _ => 1
            })
            .ToList();

        return limits.Count == 0 ? null : Math.Max(1, (int)Math.Floor(limits.Min()));
    }

    private static IEnumerable<AiReportDateRange> Split(AiReportDateRange range, int? maxDays)
    {
        if (maxDays is null)
        {
            yield return range;
            yield break;
        }

        for (var start = range.Start; start <= range.End; start = start.AddDays(maxDays.Value))
        {
            var end = start.AddDays(maxDays.Value - 1);
            yield return new AiReportDateRange(start, end < range.End ? end : range.End);
        }
    }

    private static string Format(OpenAiTool tool, string name, DateOnly day, TimeOnly time)
        => FindProperty(tool, name)?.Format == DateTimeFormat
            ? day.ToDateTime(time).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)
            : FormatDay(day);

    private static string FormatDay(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateOnly? ReadDay(JsonObject? arguments, string name)
    {
        var text = arguments is not null && FindKey(arguments, name) is { } key && arguments[key] is JsonValue value && value.TryGetValue<string>(out var read)
            ? read
            : null;

        return text is { Length: >= 10 } && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
    }

    private static OpenAiPropertyDefinition? FindProperty(OpenAiTool tool, string name)
        => tool.Parameters?.Properties?.FirstOrDefault(property => property.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static string? FindKey(JsonObject arguments, string name)
        => arguments.Select(property => property.Key).FirstOrDefault(key => key.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static JsonObject? ReadNested(JsonObject arguments)
        => FindKey(arguments, NestedParametersName) is { } key && arguments[key] is JsonValue value && value.TryGetValue<string>(out var text)
            ? Parse(text)
            : null;

    private static JsonObject Parse(string? json)
    {
        try
        {
            return JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>startDate, startDateTime, startCreatedAt, createStartDate, BaslangicTarihi …</summary>
    [GeneratedRegex(@"^(start|\w+Start)(Date|Time|CreatedAt|UpdatedAt|At)\w*$|^Ba[sş]lang[iı][cç](Tarihi)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StartNamePattern();

    [GeneratedRegex(@"start|ba[sş]lang[iı][cç]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StartWordPattern();

    /// <summary>"en fazla 24 saatlik", "en çok 7 gündür", "en fazla 1 ay".</summary>
    [GeneratedRegex(@"en (fazla|çok) (?<count>\d{1,3}) (?<unit>saat|gün|hafta|ay)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MaxRangePattern();
}
