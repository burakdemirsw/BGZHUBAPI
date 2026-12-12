using System;
using System.Linq;
using System.Text.Json;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Sağlayıcı yanıtında alan arar: <c>customer.fullName</c>, <c>orderPackages[0].trackingInfo.trackingNumber</c>,
/// <c>packageHistories[status=Created].createdDate</c>. Alan adları büyük / küçük harf duyarsızdır.
/// </summary>
internal static class ExportJsonPath
{
    internal static JsonElement? Find(JsonElement element, string path)
    {
        var current = element;
        foreach (var segment in path.Split('.'))
        {
            var bracket = segment.IndexOf('[');
            var name = bracket < 0 ? segment : segment[..bracket];

            // Yol dizi seçimiyle başlayabilir: "[0].name", ".name"
            if (name.Length > 0 && !TryGetProperty(current, name, out current))
                return null;

            if (bracket >= 0 && !TrySelectItem(current, segment[(bracket + 1)..].TrimEnd(']'), out current))
                return null;
        }

        return NullIfEmpty(current);
    }

    internal static JsonElement? NullIfEmpty(JsonElement value)
        => value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : value;

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    /// <param name="selector">Sıra numarası ya da <c>alan=değer</c>.</param>
    private static bool TrySelectItem(JsonElement array, string selector, out JsonElement item)
    {
        item = default;
        if (array.ValueKind != JsonValueKind.Array)
            return false;

        if (int.TryParse(selector, out var index))
        {
            if (index >= array.GetArrayLength())
                return false;

            item = array[index];
            return true;
        }

        var parts = selector.Split('=', 2);
        item = array.EnumerateArray().FirstOrDefault(candidate =>
            TryGetProperty(candidate, parts[0], out var value)
            && string.Equals(value.ToString(), parts[^1], StringComparison.OrdinalIgnoreCase));

        return item.ValueKind != JsonValueKind.Undefined;
    }
}
