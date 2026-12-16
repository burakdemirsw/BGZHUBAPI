using System;
using System.Linq;
using System.Text.Json;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Araç sonucunun asıl kayıt listesi. Sonuç çoğu zaman sayfa bilgisiyle sarılı gelir (<c>{ Page, Count, HasMore, Orders: [...] }</c>);
/// ekrandaki tablo ve modele giden önizleme aynı listeyi seçer.
/// </summary>
internal static class AiToolResultCollection
{
    private static readonly string[] PreferredPropertyNames = ["items", "data", "rows", "results", "products", "records", "list"];

    /// <summary>
    /// Kök nesnedeki asıl listenin alan adı: önce bilinen adlar, yoksa tek dizi alanı. Kök nesne değilse ya da birden çok
    /// dizi alanı arasında seçilemiyorsa <c>null</c>.
    /// </summary>
    internal static string? FindListPropertyName(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        var arrayProperties = root
            .EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Array)
            .Select(property => property.Name)
            .ToList();

        foreach (var preferred in PreferredPropertyNames)
        {
            var match = arrayProperties.FirstOrDefault(name => string.Equals(name, preferred, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
        }

        return arrayProperties.Count == 1 ? arrayProperties[0] : null;
    }
}
