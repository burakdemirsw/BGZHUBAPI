using System;
using System.Collections.Generic;

namespace Extension.Domain.Entities;

/// <summary>AI aracının (function tool) tipi: yalnız veri okur ya da karşı sistemde kaydı değiştirir.</summary>
public static class ExtensionToolTypes
{
    /// <summary>Yalnız okur (sipariş, ürün, stok listeleme …).</summary>
    public const string Read = "READ";

    /// <summary>Karşı sistemde kaydı değiştirir (stok / fiyat güncelleme, soru cevaplama, iade onayı …).</summary>
    public const string Write = "WRITE";

    /// <summary>Yazma aracının açıklamasında bulunması zorunlu ifade; tip koddan bu ifadeyle okunur.</summary>
    public const string WriteDescriptionMarker = "yazma işlemidir";

    /// <summary>Aracın tipini açıklamasından çözer: <see cref="WriteDescriptionMarker"/> geçiyorsa yazma, yoksa okuma.</summary>
    public static string FromDescription(string? description) =>
        description is not null && description.Contains(WriteDescriptionMarker, StringComparison.OrdinalIgnoreCase)
            ? Write
            : Read;

    /// <summary>Okuma işleminin adındaki fiiller; ad <c>{sağlayıcı}_{fiil}_{nesne}</c> biçimindedir (ikas_get_orders).</summary>
    private static readonly HashSet<string> ReadVerbs = new(StringComparer.OrdinalIgnoreCase) { "get", "search", "find", "track" };

    /// <summary>
    /// İşlemin tipini adındaki fiilden çözer. Fiili tanınmayan işlem yazma sayılır: yeni bir yazma işlemi istek loguna
    /// düşmeden kalmasın.
    /// </summary>
    public static string FromToolName(string toolName)
    {
        var parts = toolName.Split('_', 3);
        return parts.Length > 1 && ReadVerbs.Contains(parts[1]) ? Read : Write;
    }
}
