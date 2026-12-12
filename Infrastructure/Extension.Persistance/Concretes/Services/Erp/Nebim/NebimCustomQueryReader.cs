using System;
using System.Linq;
using System.Text.Json.Nodes;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Özel sorgu araçlarının çağrı argümanlarından ve Nebim yanıtından kayda geçecek bilgiyi okur.
/// </summary>
internal static class NebimCustomQueryReader
{
    internal sealed record SavedQuery(string Name, string Description, string SqlText, string? Parameters, string? ResultColumns);

    /// <summary>
    /// Kaydedilen sorgu; Nebim sorguyu reddettiyse (araç çalışır ama <c>Success</c> false döner) null.
    /// </summary>
    internal static SavedQuery? ReadSaved(NebimToolExecutionResponse execution)
    {
        var result = ReadFirstRow(execution.ResponseJson);
        if (result is null || ReadText(result, "Success")?.ToLowerInvariant() is not ("true" or "1"))
            return null;

        var arguments = ReadFirstRow(execution.ArgumentsJson);
        var name = NebimCustomQueryTools.NormalizeName(ReadText(result, "ProcedureName") ?? ReadText(arguments, "Name"));
        var sqlText = ReadText(arguments, "SqlText");
        if (name.Length == 0 || sqlText is null)
            return null;

        return new SavedQuery(
            name,
            ReadText(arguments, "Description") ?? name,
            sqlText,
            ReadText(result, "Parameters"),
            ReadText(result, "ResultColumns"));
    }

    /// <summary><c>run_custom_query</c> argümanlarındaki sorgu adı; okunamazsa boş.</summary>
    internal static string ReadQueryName(string? argumentsJson)
        => NebimCustomQueryTools.NormalizeName(ReadText(ReadFirstRow(argumentsJson), "Name"));

    private static JsonObject? ReadFirstRow(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonNode.Parse(json) switch
        {
            JsonObject row => row,
            JsonArray rows => rows.OfType<JsonObject>().FirstOrDefault(),
            _ => null
        };
    }

    private static string? ReadText(JsonObject? row, string name)
    {
        var value = row?.FirstOrDefault(column => column.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value?.ToString().Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
