using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>Özel sorgunun parametreleri: adları sorgu metninden çıkarır, kayıtlı sorguya verilen değerleri eşler.</summary>
internal static partial class NebimQueryParameters
{
    private const string Separator = ", ";

    // Sayfa bilgisi aracın kendi alanlarındadır; model burada da yazarsa yok sayılır.
    private static readonly HashSet<string> PagingNames = new(StringComparer.OrdinalIgnoreCase) { "Page", "PageSize" };

    /// <summary>Metinde geçen <c>@Ad</c>'lar, ilk geçtikleri sırayla. Tırnak içindeki metin (ör. e-posta) sayılmaz.</summary>
    internal static List<string> FindNames(string sqlText)
        => ParameterPattern().Matches(TextLiteralPattern().Replace(sqlText, "''"))
            .Select(match => match.Groups["name"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    internal static string? Join(IReadOnlyCollection<string> names) => names.Count == 0 ? null : string.Join(Separator, names);

    /// <summary>
    /// Kayıtlı sorgunun bütün parametreleri, verilen değerlerle; verilmeyen parametre boş kalır. Sorguda olmayan ad sessizce
    /// atılmaz: model süzgecin uygulandığını sanmasın.
    /// </summary>
    /// <param name="storedNames">Kayıttaki adlar, virgülle ayrılmış.</param>
    internal static (string? Json, string? Error) Bind(string? storedNames, string? valuesJson)
    {
        JsonObject values;
        try
        {
            if (JsonNode.Parse(string.IsNullOrWhiteSpace(valuesJson) ? "{}" : valuesJson) is not JsonObject parsed)
                return (null, InvalidJsonMessage);

            values = parsed;
        }
        catch (JsonException)
        {
            return (null, InvalidJsonMessage);
        }

        var names = (storedNames ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var given = values
            .Select(value => (Name: value.Key.TrimStart('@'), Value: value.Value))
            .Where(value => !PagingNames.Contains(value.Name) || names.Contains(value.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var unknown = given.Select(value => value.Name).Where(name => !names.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unknown.Count > 0)
            return (null, $"Bu sorguda olmayan parametre: {string.Join(Separator, unknown)}. Parametreleri: {(names.Length == 0 ? "yok" : string.Join(Separator, names))}");

        var bound = names.Select(name => KeyValuePair.Create(
            name,
            given.Find(value => value.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value?.DeepClone()));
        return (new JsonObject(bound).ToJsonString(), null);
    }

    private const string InvalidJsonMessage = "Parameters bir JSON nesnesi olmalı, ör. {\"StartDate\":\"2026-12-01\"}";

    [GeneratedRegex(@"'(?:[^']|'')*'")]
    private static partial Regex TextLiteralPattern();

    [GeneratedRegex(@"(?<![@\w])@(?<name>[A-Za-z]\w*)", RegexOptions.CultureInvariant)]
    private static partial Regex ParameterPattern();
}
