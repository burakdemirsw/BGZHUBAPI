using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>AI'dan {"items": [...]} biçiminde istenen cevabın çözümü ve isteğe giren metnin kısaltılması.</summary>
internal static class StorefrontAiJson
{
    /// <summary>Biçim beklenen gibi değilse null döner (boş liste: kayıt yok). <paramref name="map"/>'in null döndüğü öğe atılır.</summary>
    public static IReadOnlyList<T>? ParseItems<T>(string raw, Func<JsonElement, T?> map) where T : class
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;

        try
        {
            using var document = JsonDocument.Parse(raw[start..(end + 1)]);
            if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return null;

            return items.EnumerateArray()
                .Where(i => i.ValueKind == JsonValueKind.Object)
                .Select(map)
                .OfType<T>()
                .ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Alanın metni; yoksa, metin değilse ya da boşsa null.</summary>
    public static string? Read(JsonElement item, string name, int maxLength)
        => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text
            ? Truncate(text, maxLength)
            : null;

    public static string OneLine(string value, int maxLength)
        => Truncate(string.Join(' ', value.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim(), maxLength);

    public static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
}
