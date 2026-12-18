using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Inbox.Persistance.Concretes.Services.Common;

/// <summary>Mesaj Merkezi'nin metin yardımcıları.</summary>
internal static partial class InboxText
{
    private const int PreviewMaxLength = 200;

    /// <summary>Boş metni null yapar, uzun metni sınırda keser.</summary>
    public static string? Truncate(string? value, int maxLength)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length <= maxLength ? text : text[..maxLength];
    }

    /// <summary>Listede görünen tek satırlık metin; yazısı olmayan (yalnız kart / dosya) mesajda kısa açıklama.</summary>
    public static string Preview(string? content)
    {
        var text = Whitespace().Replace(content ?? string.Empty, " ").Trim();
        if (text.Length == 0)
            return "Kart gönderildi";
        return text.Length <= PreviewMaxLength ? text : text[..(PreviewMaxLength - 1)] + "…";
    }

    /// <summary>
    /// Mesajın tek satırlık metni; yazısı yoksa doğrudan mesajın ilk ekinin adı ("Fotoğraf", "Reels paylaştı"), o da yoksa kısa
    /// açıklama (alıntılanan mesajda kullanılır).
    /// </summary>
    public static string Preview(string? content, string? cardsJson)
    {
        if (!string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(cardsJson))
            return Preview(content);

        try
        {
            using var document = JsonDocument.Parse(cardsJson);
            if (document.RootElement is { ValueKind: JsonValueKind.Array } parts && parts.GetArrayLength() > 0
                && parts[0].ValueKind == JsonValueKind.Object && parts[0].TryGetProperty("label", out var label)
                && label.ValueKind == JsonValueKind.String && label.GetString() is { Length: > 0 } text)
                return Preview(text);
        }
        catch (JsonException)
        {
            // Bozuk kart: kısa açıklama
        }
        return Preview(content);
    }

    public static JsonElement? ParseCards(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
