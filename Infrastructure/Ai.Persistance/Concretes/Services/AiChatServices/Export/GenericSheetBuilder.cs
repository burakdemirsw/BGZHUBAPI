using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Düzeni tanımlı olmayan listeyi (ERP sorguları, ödeme ve yorum listeleri) alanlarıyla yazar: iç içe nesneler kolona,
/// kayıttaki nesne listesi satıra açılır. Kolonun biçimi değerlerinden çıkarılır.
/// </summary>
internal static partial class GenericSheetBuilder
{
    private const int MaxColumns = 100;
    private const int MaxDepth = 3;

    // Excel 15 basamaktan uzun sayıyı yuvarlar; barkod, takip no gibi uzun sayılar metin yazılır.
    private const int MaxNumberDigits = 11;

    internal static ExportSheet Build(IReadOnlyList<JsonElement> records)
    {
        var rows = records.SelectMany(Flatten).ToList();
        var columns = new List<(ExportSheetColumn Column, object?[] Cells)>();

        foreach (var name in rows.SelectMany(row => row.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (columns.Count == MaxColumns)
                break;

            var values = rows.ConvertAll(row => row.TryGetValue(name, out var value) ? value : (JsonElement?)null);
            if (BuildColumn(name, values) is { } column)
                columns.Add(column);
        }

        return new ExportSheet(
            [.. columns.Select(column => column.Column)],
            [.. Enumerable.Range(0, rows.Count).Select(index => columns.Select(column => column.Cells[index]).ToArray())],
            records.Count);
    }

    /// <summary>Boş kolon ve yalnız teknik kimlik (GUID) taşıyan kolon için null.</summary>
    private static (ExportSheetColumn Column, object?[] Cells)? BuildColumn(string name, List<JsonElement?> values)
    {
        var texts = values.ConvertAll(value => value is { } element ? ExportValueReader.ReadText(element) : null);
        var filled = texts.Where(text => text is not null).ToList();
        if (filled.Count == 0 || filled.TrueForAll(text => Guid.TryParse(text, out _)))
            return null;

        var kind = ResolveKind(name, values);
        var cells = new object?[values.Count];
        for (var index = 0; index < values.Count; index++)
        {
            cells[index] = (kind, values[index]) switch
            {
                (_, null) => null,
                (ExportValueKind.Date, { } element) => ExportValueReader.ReadDate(element),
                (ExportValueKind.Number or ExportValueKind.Money, { } element) => ExportValueReader.ReadNumber(element),
                _ => texts[index]
            };
        }

        return (new ExportSheetColumn(ExportHeaderNames.Resolve(name), kind), cells);
    }

    private static ExportValueKind ResolveKind(string name, List<JsonElement?> values)
    {
        var filled = values
            .OfType<JsonElement>()
            .Where(value => ExportValueReader.ReadText(value) is not null)
            .ToList();

        if (filled.TrueForAll(value => value.ValueKind == JsonValueKind.String && IsoDatePattern().IsMatch(value.GetString()!)))
            return ExportValueKind.Date;

        var isNumber = !CodeNamePattern().IsMatch(name)
            && filled.TrueForAll(value => value.ValueKind == JsonValueKind.Number && value.GetRawText().Split('.')[0].Length <= MaxNumberDigits);

        if (!isNumber)
            return ExportValueKind.Text;

        return MoneyNamePattern().IsMatch(name) ? ExportValueKind.Money : ExportValueKind.Number;
    }

    private static IEnumerable<Dictionary<string, JsonElement>> Flatten(JsonElement record)
    {
        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        JsonElement? lines = null;
        Collect(record, prefix: string.Empty, depth: 0, fields, ref lines);

        if (lines is null)
        {
            yield return fields;
            yield break;
        }

        foreach (var line in lines.Value.EnumerateArray())
        {
            var row = new Dictionary<string, JsonElement>(fields, StringComparer.OrdinalIgnoreCase);
            JsonElement? nestedLines = null;
            Collect(line, prefix: string.Empty, depth: 1, row, ref nestedLines);
            yield return row;
        }
    }

    /// <summary>Alanları toplar; kayıttaki ilk nesne listesi satırlara açılmak üzere ayrılır.</summary>
    private static void Collect(JsonElement element, string prefix, int depth, Dictionary<string, JsonElement> fields, ref JsonElement? lines)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;

        foreach (var property in element.EnumerateObject())
        {
            var name = prefix + property.Name;
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                if (depth < MaxDepth)
                    Collect(property.Value, $"{name}.", depth + 1, fields, ref lines);
                continue;
            }

            if (depth == 0 && lines is null && IsObjectList(property.Value))
            {
                lines = property.Value;
                continue;
            }

            // Satırdaki alan kayıttakiyle aynı adı taşıyorsa ikisi de kalır.
            if (!fields.TryAdd(name, property.Value))
                fields.TryAdd($"line.{name}", property.Value);
        }
    }

    private static bool IsObjectList(JsonElement value)
        => value.ValueKind == JsonValueKind.Array
            && value.GetArrayLength() > 0
            && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Object);

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}($|[T ]\d{2}:\d{2})")]
    private static partial Regex IsoDatePattern();

    [GeneratedRegex(@"(code|no|number|barcode|id|phone|kodu|year)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CodeNamePattern();

    [GeneratedRegex(@"(price|amount|total|fiyat|tutar)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MoneyNamePattern();
}
