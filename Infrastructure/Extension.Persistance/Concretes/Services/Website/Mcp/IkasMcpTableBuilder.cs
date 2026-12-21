using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website.Mcp;

/// <summary>
/// Okunan kayıtları modelin seçtiği Türkçe başlıklı kolonlarla sohbet tablosuna çevirir. Ham yanıt ekrana verilmez: alan
/// adları İngilizcedir ve kayıtların teknik kimliklerini taşır.
/// </summary>
internal static class IkasMcpTableBuilder
{
    /// <summary>Kolon seçilmemişse ya da yanıtta kayıt listesi yoksa null.</summary>
    internal static IkasMcpTable? Build(JsonElement data, IReadOnlyCollection<IkasMcpColumn>? columns)
    {
        var selected = (columns ?? [])
            .Where(column => !string.IsNullOrWhiteSpace(column.Title) && !string.IsNullOrWhiteSpace(column.Path))
            .DistinctBy(column => column.Title!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (selected.Count == 0 || FindList(data) is not { } list)
            return null;

        var rows = list.Items
            .Select(item => selected.ToDictionary(column => column.Title!.Trim(), column => ReadText(item, column.Path!.Trim().Split('.'))))
            .ToList();

        return rows.Count == 0 ? null : new IkasMcpTable(rows, list.TotalCount);
    }

    /// <summary>
    /// İlk işlemin kayıtları: İkas'ın sayfalı yanıtında <c>data</c> dizisi, Shopify'da <c>nodes</c> / <c>edges[].node</c>, diğerlerinde
    /// dizinin kendisi. Shopify'ın sohbet araçları da bu tabloyu kullanır.
    /// </summary>
    private static (List<JsonElement> Items, int? TotalCount)? FindList(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var operation in data.EnumerateObject())
        {
            if (operation.Value.ValueKind == JsonValueKind.Array)
                return ([.. operation.Value.EnumerateArray()], null);

            if (operation.Value.ValueKind == JsonValueKind.Object
                && operation.Value.TryGetProperty("data", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                int? totalCount = operation.Value.TryGetProperty("count", out var count) && count.TryGetInt32(out var value) ? value : null;
                return ([.. items.EnumerateArray()], totalCount);
            }

            // Shopify bağlantısı (connection): kayıtlar nodes dizisinde ya da edges[].node'da; toplam sayı dönmez.
            if (operation.Value.ValueKind == JsonValueKind.Object
                && operation.Value.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
                return ([.. nodes.EnumerateArray()], null);

            if (operation.Value.ValueKind == JsonValueKind.Object
                && operation.Value.TryGetProperty("edges", out var edges) && edges.ValueKind == JsonValueKind.Array)
                return ([.. edges.EnumerateArray().Select(edge => edge.ValueKind == JsonValueKind.Object && edge.TryGetProperty("node", out var node) ? node : edge)], null);
        }

        return null;
    }

    /// <summary>Yol bir dizinin içinden geçiyorsa elemanların değerleri virgülle birleşir.</summary>
    private static string? ReadText(JsonElement element, ReadOnlySpan<string> path)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return null;

            case JsonValueKind.Array:
                var texts = new List<string>();
                foreach (var item in element.EnumerateArray())
                {
                    if (ReadText(item, path) is { Length: > 0 } text)
                        texts.Add(text);
                }

                return texts.Count == 0 ? null : string.Join(", ", texts);

            case JsonValueKind.Object:
                return path.Length > 0 && element.TryGetProperty(path[0], out var child) ? ReadText(child, path[1..]) : null;

            case JsonValueKind.True:
                return "Evet";

            case JsonValueKind.False:
                return "Hayır";

            default:
                return path.Length == 0 ? element.ToString() : null;
        }
    }
}
