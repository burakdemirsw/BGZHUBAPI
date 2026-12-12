using System;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;
/// <summary>
/// Sayfalı Nebim SP'leri toplam kayıt sayısını her satırda (TotalCount, TotalPages) döner.
/// Toplam satırlardan ayrılır: ekranda kolon olarak tekrarlanmaz, modele ve tabloya gerçek toplam gider.
/// </summary>
internal static class NebimPagingColumnReader
{
    private const string TotalCountColumn = "TotalCount";
    private const string TotalPagesColumn = "TotalPages";

    private static readonly JsonSerializerOptions WriteOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Satırlarda toplam kolonu yoksa ya da JSON satır dizisi değilse girdiyi aynen, toplamı null döner.
    /// </summary>
    internal static (string ResponseJson, int? TotalCount) Extract(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson) || !responseJson.Contains(TotalCountColumn, StringComparison.OrdinalIgnoreCase))
            return (responseJson, null);

        try
        {
            if (JsonNode.Parse(responseJson) is not JsonArray rows
                || rows.FirstOrDefault() is not JsonObject firstRow
                || ReadTotal(firstRow) is not { } totalCount)
                return (responseJson, null);

            foreach (var row in rows.OfType<JsonObject>())
                RemovePagingColumns(row);

            return (rows.ToJsonString(WriteOptions), totalCount);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return (responseJson, null);
        }
    }

    private static int? ReadTotal(JsonObject row)
    {
        var value = row.FirstOrDefault(column => IsColumn(column.Key, TotalCountColumn)).Value;
        return value is not null && int.TryParse(value.ToString(), out var total) ? total : null;
    }

    private static void RemovePagingColumns(JsonObject row)
    {
        var pagingColumns = row
            .Select(column => column.Key)
            .Where(name => IsColumn(name, TotalCountColumn) || IsColumn(name, TotalPagesColumn))
            .ToList();

        foreach (var name in pagingColumns)
            row.Remove(name);
    }

    private static bool IsColumn(string name, string expected) => string.Equals(name, expected, StringComparison.OrdinalIgnoreCase);
}
