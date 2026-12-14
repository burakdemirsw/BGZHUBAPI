using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <summary>
/// İşlemin GraphQL şemasını (SDL) modele verilecek boya indirir: sipariş işlemlerinin şeması 50 bin karakteri bulur ve
/// sorunun her araç turunda yeniden gönderilir. Girdi tipleri eksiksiz kalır (eksik alanla istek kurulamaz), çıktı tipleri
/// işleme yakın olandan başlayarak sığdığı kadar yazılır.
/// </summary>
internal static partial class GraphQlSchemaText
{
    private const int MaxOutputTypesLength = 9_000;
    private const int MaxDescriptionLength = 220;
    private const string OutputTypeKind = "type";

    private sealed record Definition(string Kind, string Name, string Text);

    /// <param name="typeNames">Verilirse yalnız bu tipler döner.</param>
    internal static string Build(string schema, IReadOnlyCollection<string>? typeNames = null)
    {
        ArgumentNullException.ThrowIfNull(schema);

        var (signature, definitions) = Parse(Compact(schema));
        return typeNames is { Count: > 0 }
            ? BuildTypes(definitions, typeNames)
            : BuildOperation(signature, definitions);
    }

    private static string BuildTypes(Dictionary<string, Definition> definitions, IReadOnlyCollection<string> typeNames)
    {
        var found = typeNames.Where(definitions.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
        var missing = typeNames.Except(found, StringComparer.Ordinal).ToList();
        var text = string.Join('\n', found.Select(name => definitions[name].Text));

        return missing.Count == 0 ? text : $"{text}\n# Bu işlemin şemasında yok: {string.Join(", ", missing)}".TrimStart();
    }

    private static string BuildOperation(string signature, Dictionary<string, Definition> definitions)
    {
        var builder = new StringBuilder(signature);
        var omitted = new List<string>();
        var outputLength = 0;

        // Genişliğine gezilir: işlemin doğrudan döndürdüğü tip, onun alanlarının tiplerinden önce yazılır.
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(FindReferences(signature, definitions, visited));
        while (queue.TryDequeue(out var name))
        {
            var definition = definitions[name];
            if (definition.Kind == OutputTypeKind && (outputLength += definition.Text.Length) > MaxOutputTypesLength)
            {
                outputLength -= definition.Text.Length;
                omitted.Add(name);
                continue;
            }

            builder.Append('\n').Append(definition.Text);
            foreach (var reference in FindReferences(definition.Text, definitions, visited))
                queue.Enqueue(reference);
        }

        if (omitted.Count > 0)
            builder.Append($"\n# Alanları burada yazmayan tipler (gerekirse typeNames ile iste): {string.Join(", ", omitted)}");

        return builder.ToString();
    }

    private static List<string> FindReferences(string text, Dictionary<string, Definition> definitions, HashSet<string> visited)
        => text.Split('\n')
            .Where(line => !line.TrimStart().StartsWith('#'))
            .SelectMany(line => TypeNamePattern().Matches(line).Select(match => match.Value))
            .Where(name => definitions.ContainsKey(name) && visited.Add(name))
            .ToList();

    private static (string Signature, Dictionary<string, Definition> Definitions) Parse(string schema)
    {
        var starts = DefinitionStartPattern().Matches(schema);
        var definitions = new Dictionary<string, Definition>(StringComparer.Ordinal);

        for (var index = 0; index < starts.Count; index++)
        {
            var start = starts[index];
            var end = index + 1 < starts.Count ? starts[index + 1].Index : schema.Length;
            var name = start.Groups["name"].Value;
            definitions[name] = new Definition(start.Groups["kind"].Value, name, schema[start.Index..end].Trim());
        }

        return (schema[..(starts.Count > 0 ? starts[0].Index : schema.Length)].Trim(), definitions);
    }

    /// <summary>Blok açıklamaları tek satır yapar, boş olanları ve satır başı boşlukları atar.</summary>
    private static string Compact(string schema)
    {
        var text = DescriptionPattern().Replace(schema.ReplaceLineEndings("\n"), match =>
        {
            var description = string.Join(' ', match.Groups["text"].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (description is "" or "undefined")
                return string.Empty;

            return "# " + (description.Length <= MaxDescriptionLength ? description : description[..MaxDescriptionLength] + "…");
        });

        // Argümanların arasındaki yalnız virgül olan satırlar da atılır; GraphQL'de virgül isteğe bağlıdır.
        return string.Join('\n', text.Split('\n')
            .Select(line => line.Length > 0 && char.IsWhiteSpace(line[0]) ? " " + line.Trim() : line.TrimEnd())
            .Where(line => line.Trim() is not ("" or ",")));
    }

    [GeneratedRegex("\"\"\"(?<text>.*?)\"\"\"", RegexOptions.Singleline)]
    private static partial Regex DescriptionPattern();

    [GeneratedRegex(@"^(?<kind>type|input|enum|interface|union|scalar) (?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex DefinitionStartPattern();

    [GeneratedRegex(@"\b[A-Z]\w*\b")]
    private static partial Regex TypeNamePattern();
}
