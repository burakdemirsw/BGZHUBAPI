using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <summary>
/// Modelin yazdığı GraphQL sorgusundaki sipariş listelerinin (<c>listOrder</c>) tarih aralığını gönderilmeden denetler; kural
/// hazır araçlarla aynıdır (<see cref="IkasOrderRange"/>). Aynı sorguya takma adla yazılan listelerin aralıkları toplanır.
/// </summary>
internal static partial class IkasOrderQueryGuard
{
    private static readonly string[] StartNames = ["gte", "gt"];
    private static readonly string[] EndNames = ["lte", "lt"];

    /// <param name="variables">Tarihleri milisaniyeye çevrilmiş değişkenler (<see cref="GraphQlTimestamps.ToRequest"/>).</param>
    internal static void Validate(string document, JsonObject? variables, DateTimeOffset now)
    {
        var total = TimeSpan.Zero;

        // Metin ve yorumların içindeki parantez ve alan adları sorgunun parçası değildir.
        foreach (Match list in OrderListPattern().Matches(LiteralPattern().Replace(document, "\"\"")))
        {
            var arguments = list.Groups["arguments"].Value;
            if (!IsTargeted(arguments, variables))
                total += FindRange(arguments, variables, now) ?? throw AppErrors.IkasOrderRangeRequired(IkasOrderRange.MaxDays);
        }

        if (total > IkasOrderRange.MaxLength)
            throw AppErrors.IkasOrderRangeTooLong(IkasOrderRange.MaxDays);
    }

    /// <summary>Belirli sipariş ya da müşteri aranıyor; gönderilmeyen değişken süzgeç sayılmaz.</summary>
    private static bool IsTargeted(string arguments, JsonObject? variables)
        => TargetPattern().Matches(arguments).Any(target => !target.Groups["variable"].Success || ReadVariable(target, variables) is not null);

    /// <summary>Listenin tarih süzgeçlerinin en kısası; başlangıcı yazılı süzgeç yoksa null.</summary>
    private static TimeSpan? FindRange(string arguments, JsonObject? variables, DateTimeOffset now)
        => DateFilterPattern().Matches(arguments)
            .Select(filter => filter.Groups["variable"].Success
                ? ReadBounds(ReadVariable(filter, variables) as JsonObject)
                : ReadBounds(filter.Groups["bounds"].Value, variables))
            .Select(bounds => ReadLength(bounds, now))
            .Min();

    private static Dictionary<string, long> ReadBounds(string bounds, JsonObject? variables)
        => ToBounds(BoundPattern().Matches(bounds).Select(bound => (
            bound.Groups["name"].Value,
            bound.Groups["variable"].Success ? ReadMilliseconds(ReadVariable(bound, variables)) : ReadMilliseconds(bound.Groups["value"].Value))));

    private static Dictionary<string, long> ReadBounds(JsonObject? filter)
        => ToBounds((filter ?? []).Select(bound => (bound.Key, ReadMilliseconds(bound.Value))));

    private static Dictionary<string, long> ToBounds(IEnumerable<(string Name, long? Value)> bounds)
        => bounds.Where(bound => bound.Value is not null)
            .GroupBy(bound => bound.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Value!.Value, StringComparer.Ordinal);

    private static TimeSpan? ReadLength(Dictionary<string, long> bounds, DateTimeOffset now)
    {
        if (bounds.ContainsKey("eq"))
            return TimeSpan.Zero;
        if (Find(bounds, StartNames) is not { } start)
            return null;

        var length = TimeSpan.FromMilliseconds((Find(bounds, EndNames) ?? now.ToUnixTimeMilliseconds()) - start);
        return length > TimeSpan.Zero ? length : TimeSpan.Zero;
    }

    private static long? Find(Dictionary<string, long> bounds, string[] names)
        => names.Where(bounds.ContainsKey).Select(name => (long?)bounds[name]).FirstOrDefault();

    private static JsonNode? ReadVariable(Match match, JsonObject? variables) => variables?[match.Groups["variable"].Value];

    private static long? ReadMilliseconds(JsonNode? value) => value is JsonValue ? ReadMilliseconds(value.ToString()) : null;

    private static long? ReadMilliseconds(string text)
        => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var milliseconds) ? milliseconds : null;

    /// <summary>Blok metin, metin ve yorum.</summary>
    [GeneratedRegex("\"\"\"[\\s\\S]*?\"\"\"|\"(?:\\\\.|[^\"\\\\])*\"|#[^\\r\\n]*")]
    private static partial Regex LiteralPattern();

    /// <summary>Sorgunun kendi adı da listOrder olabilir; o liste değildir.</summary>
    [GeneratedRegex(@"(?<!\bquery\s+)\blistOrder\b\s*(?:\((?<arguments>[^)]*)\))?")]
    private static partial Regex OrderListPattern();

    [GeneratedRegex(@"\b(?:id|orderNumber|customerId|customerEmail)\s*:\s*(?:\$(?<variable>\w+)|(?!null\b)\S)")]
    private static partial Regex TargetPattern();

    [GeneratedRegex(@"\b(?:orderedAt|updatedAt|closedAt)\s*:\s*(?:\$(?<variable>\w+)|\{(?<bounds>[^}]*)\})")]
    private static partial Regex DateFilterPattern();

    [GeneratedRegex(@"\b(?<name>gte|gt|lte|lt|eq)\s*:\s*(?:\$(?<variable>\w+)|(?<value>\d+))")]
    private static partial Regex BoundPattern();
}
