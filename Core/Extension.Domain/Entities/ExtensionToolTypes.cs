using System;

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
}
