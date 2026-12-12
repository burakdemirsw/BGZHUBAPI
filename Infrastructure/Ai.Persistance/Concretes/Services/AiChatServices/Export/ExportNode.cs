using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Kaydın ya da alt satırının alan dizini. Her hücre için birçok ad denendiğinden alanlar kayıt başına bir kez okunur;
/// binlerce kayıtlı listede alanlar her denemede baştan taranmaz.
/// </summary>
internal sealed class ExportNode
{
    private static readonly char[] PathSeparators = ['.', '['];

    private readonly Dictionary<string, JsonElement> _properties = new(StringComparer.OrdinalIgnoreCase);

    internal ExportNode(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;

        foreach (var property in element.EnumerateObject())
            _properties.TryAdd(property.Name, property.Value);
    }

    internal IReadOnlyDictionary<string, JsonElement> Properties => _properties;

    /// <summary>Yolun gösterdiği değer (bkz. <see cref="ExportJsonPath"/>); yoksa ya da boşsa null.</summary>
    internal JsonElement? Find(string path)
    {
        var headLength = path.IndexOfAny(PathSeparators);
        if (!_properties.TryGetValue(headLength < 0 ? path : path[..headLength], out var value))
            return null;

        return headLength < 0 ? ExportJsonPath.NullIfEmpty(value) : ExportJsonPath.Find(value, path[headLength..]);
    }
}
