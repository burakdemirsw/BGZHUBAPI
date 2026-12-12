using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Listeleme tool'unun tek sayfası: kayıtlar ve sağlayıcının sayfa bilgileri. Yanıt yapısı sağlayıcıya göre değiştiğinden
/// kayıt dizisi ada göre değil, kökteki (yoksa bir alt düzeydeki) en uzun nesne dizisi olarak bulunur.
/// </summary>
internal sealed record MarketplaceListPage(
    IReadOnlyList<JsonElement> Records,
    int? TotalCount,
    int? TotalPages,
    bool? HasMore,
    string? NextCursor,
    bool IsTruncated)
{
    private const int MaxSearchDepth = 3;

    private static readonly string[] TotalCountNames = ["totalElements", "totalCount", "total"];
    private static readonly string[] TotalPagesNames = ["totalPages", "pageCount"];
    private static readonly string[] HasMoreNames = ["hasMore", "hasNextPage", "hasNext"];
    private static readonly string[] CursorNames = ["endCursor"];
    private static readonly string[] TruncatedNames = ["isTruncated", "isScanTruncated"];

    /// <exception cref="JsonException">Yanıt geçerli bir JSON değil.</exception>
    public static MarketplaceListPage Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement.Clone();
        var records = FindRecords(root, depth: 0);

        return new MarketplaceListPage(
            records,
            ReadInt(root, TotalCountNames),
            ReadInt(root, TotalPagesNames),
            ReadBool(root, HasMoreNames),
            ReadText(root, CursorNames),
            ReadBool(root, TruncatedNames) == true);
    }

    private static IReadOnlyList<JsonElement> FindRecords(JsonElement element, int depth)
    {
        if (element.ValueKind == JsonValueKind.Array)
            return [.. element.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)];

        if (element.ValueKind != JsonValueKind.Object || depth >= MaxSearchDepth)
            return [];

        var longest = element.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Array)
            .Select(property => FindRecords(property.Value, depth))
            .OrderByDescending(records => records.Count)
            .FirstOrDefault();

        if (longest is { Count: > 0 })
            return longest;

        return element.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Object)
            .Select(property => FindRecords(property.Value, depth + 1))
            .FirstOrDefault(records => records.Count > 0) ?? [];
    }

    private static int? ReadInt(JsonElement root, string[] names)
        => int.TryParse(ReadText(root, names), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static bool? ReadBool(JsonElement root, string[] names)
        => bool.TryParse(ReadText(root, names), out var value) ? value : null;

    private static string? ReadText(JsonElement root, string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var property in root.EnumerateObject())
        {
            if (names.Contains(property.Name, StringComparer.OrdinalIgnoreCase)
                && property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Object or JsonValueKind.Array))
                return property.Value.ToString();
        }

        return null;
    }
}
