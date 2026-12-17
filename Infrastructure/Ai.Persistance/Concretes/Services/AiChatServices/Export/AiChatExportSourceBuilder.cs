using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// Ekranda gösterilen listenin dışa aktarmada yeniden okunması için gereken çağrı bilgisini (araç + argümanlar) kurar.
/// </summary>
internal static class AiChatExportSourceBuilder
{
    /// <summary>Sayfa ve görünüm argümanları: aynı listenin farklı sayfaları tek liste sayılır.</summary>
    private static readonly HashSet<string> PagingArguments = new(StringComparer.OrdinalIgnoreCase)
    {
        "page", "size", "pageSize", "limit", "offset", "after", "nextPageToken", "resultView"
    };

    /// <summary>Sağlayıcı uzun aralığı kabul etmeyince model aynı listeyi günlere bölerek çağırır; yalnız bu alanlar değişir.</summary>
    private static readonly HashSet<string> DateArguments = new(StringComparer.OrdinalIgnoreCase)
    {
        "startDate", "endDate", "startDateTime", "endDateTime", "startCreatedAt", "endCreatedAt"
    };

    /// <param name="rendered">Ekranda gösterilen liste.</param>
    /// <param name="executions">Turda çalışan bütün araçlar, çalışma sırasıyla.</param>
    internal static AiChatExportSource? Build(NebimToolExecutionResponse? rendered, IReadOnlyList<NebimToolExecutionResponse> executions)
    {
        if (rendered is not { Success: true, IsExportable: true })
            return null;

        var filter = Describe(rendered.ArgumentsJson, DateArguments);
        var arguments = executions
            .Where(execution => execution is { Success: true, IsExportable: true }
                && execution.ToolName.Equals(rendered.ToolName, StringComparison.OrdinalIgnoreCase)
                && Describe(execution.ArgumentsJson, DateArguments) == filter)
            .Select(execution => Describe(execution.ArgumentsJson, []))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new AiChatExportSource(rendered.ToolName, rendered.RouteType, arguments);
    }

    /// <summary>Aracın getirdiği aktarılabilir listelerin argümanları, sayfa alanları çıkarılmış; liste getirmediyse boş.</summary>
    internal static List<string> GetArguments(string toolName, IReadOnlyList<NebimToolExecutionResponse> executions)
        => executions
            .Where(execution => execution is { Success: true, IsExportable: true } && execution.ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase))
            .Select(execution => Describe(execution.ArgumentsJson, []))
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>Argümanların sayfa alanları (ve verilen alanlar) çıkarılmış, ada göre sıralı hâli.</summary>
    private static string Describe(string? argumentsJson, HashSet<string> ignoredArguments)
    {
        JsonObject arguments;
        try
        {
            arguments = JsonNode.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            arguments = [];
        }

        var kept = arguments
            .Where(argument => argument.Value is not null && !PagingArguments.Contains(argument.Key) && !ignoredArguments.Contains(argument.Key))
            .OrderBy(argument => argument.Key, StringComparer.Ordinal)
            .Select(argument => KeyValuePair.Create(argument.Key, (JsonNode?)argument.Value!.DeepClone()));

        return new JsonObject(kept).ToJsonString();
    }
}
