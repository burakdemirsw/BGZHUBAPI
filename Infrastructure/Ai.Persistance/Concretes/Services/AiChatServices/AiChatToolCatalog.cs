#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Tanımı modele gönderilmeyen, adı ve kısa açıklamasıyla listelenen araç.</summary>
/// <param name="ExtensionId">Aracın kaynağı; sohbetin kendi aracında null.</param>
internal sealed record AiChatCatalogEntry(string Name, string Summary, Guid? ExtensionId);

/// <summary>
/// Araç kataloğu: çok araçlı kaynağın ve seyrek kullanılan sohbet araçlarının (rapor, mail) tanımları her istekte gönderilmez,
/// adı ve kısa açıklamasıyla listelenir. Model gereken aracı <c>load_tools</c> ile yükler, tanımı sıradaki istekte gelir.
/// Araç tanımları istemin dörtte üçünü tutuyordu; yüklenen araç soru boyunca kalır.
/// </summary>
internal static class AiChatToolCatalog
{
    internal const string ToolName = "load_tools";

    /// <summary>Seyrek kullanılan, tanımı uzun sohbet araçları: istenince yüklenir.</summary>
    internal static readonly IReadOnlySet<string> DeferredSharedToolNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        AiReportChatTool.ToolName, AiReportMailChatTool.ToolName, AiChatMailChatTool.ToolName
    };

    private const string ToolsArgument = "tools";
    private const string RouteType = "tool_catalog";
    private const int MaxSummaryLength = 110;
    private const int MaxToolsPerCall = 12;

    private static readonly JsonSerializerOptions ModelJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static bool IsLoadTool(string? toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Aracın tanımı soru boyunca aynıdır; yüklenebilecek araçlar talimatta ve kaynak açılınca listelenir.</summary>
    internal static OpenAiTool GetTool() => new()
    {
        Name = ToolName,
        Description = "Adı listelenen ama tanımı sana verilmemiş araçları yükler; araçlar bir sonraki adımda kullanılabilir. "
            + "Gereken bütün araçları tek çağrıda yükle; tanımını görmediğin aracı çağırma.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                [ToolsArgument] = new()
                {
                    Type = "array",
                    Description = $"Yüklenecek araçların adları (en çok {MaxToolsPerCall}).",
                    Items = new OpenAiPropertyDefinition { Type = "string" }
                }
            },
            Required = [ToolsArgument]
        }
    };

    /// <summary>Aracın ilk cümlesi; uzun açıklamanın şeması ve kategorileri atılır.</summary>
    internal static string Summarize(string? description)
    {
        var text = string.Join(' ', (description ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var end = text.IndexOf(" | ", StringComparison.Ordinal);
        if (end >= 0)
            text = text[..end];

        var sentenceEnd = text.IndexOf(". ", StringComparison.Ordinal);
        if (sentenceEnd > 0)
            text = text[..(sentenceEnd + 1)];

        return text.Length <= MaxSummaryLength ? text : text[..(MaxSummaryLength - 1)].TrimEnd() + "…";
    }

    internal static AiChatCatalogEntry ToEntry(OpenAiTool tool, Guid? extensionId) => new(tool.Name, Summarize(tool.Description), extensionId);

    /// <summary>Katalog satırları ("- ad: açıklama").</summary>
    internal static IEnumerable<string> BuildLines(IEnumerable<AiChatCatalogEntry> entries)
        => entries.Select(entry => $"- {entry.Name}: {entry.Summary}");

    /// <summary>Sorunun başında tanımı verilmeyen araçlar, kaynağına göre; katalog boşsa null.</summary>
    internal static string? BuildInstruction(IReadOnlyList<AiChatCatalogEntry> catalog, IReadOnlyList<AiChatOpenExtension> openExtensions)
    {
        if (catalog.Count == 0)
            return null;

        var lines = new List<string>
        {
            $"ARAÇ KATALOĞU: Aşağıdaki araçların yalnız adı ve kısa açıklaması verildi. Gerekenleri {ToolName} ile tek çağrıda yükle, " +
            "tanımları sıradaki adımda gelir; yüklemeden çağırma. Soruya uyan araç burada da yoksa işlemin yapılamadığını söyle."
        };
        foreach (var group in catalog.GroupBy(entry => entry.ExtensionId))
        {
            lines.Add(group.Key is { } extensionId
                ? openExtensions.FirstOrDefault(extension => extension.Info.ExtensionId == extensionId)?.Info.Name + ":"
                : "Sohbet araçları:");
            lines.AddRange(BuildLines(group));
        }
        return string.Join("\n", lines);
    }

    /// <summary>Modelin yüklemek istediği araç adları; istek okunamıyorsa boş.</summary>
    internal static List<string> ReadToolNames(string? argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty(ToolsArgument, out var tools))
                return [];

            var names = tools.ValueKind switch
            {
                JsonValueKind.Array => tools.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()),
                // Tek ad dizi yerine metin olarak gelebilir
                JsonValueKind.String => tools.GetString()?.Split(',') ?? [],
                _ => []
            };
            return names
                .Select(name => name?.Trim())
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxToolsPerCall)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    // ResponseJson boş bırakılır: aynı turda çizilecek bir liste varsa ekranda o kalır.
    internal static NebimToolExecutionResponse BuildLoaded(IReadOnlyList<string> loaded, IReadOnlyList<string> alreadyLoaded, IReadOnlyList<string> unknown)
        => new(loaded.Count + alreadyLoaded.Count > 0, ToolName, ToolName, RouteType, string.Empty, null, null,
            loaded.Count + alreadyLoaded.Count > 0 ? null : "Bu adlarda yüklenebilecek araç yok.")
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(
                new
                {
                    success = loaded.Count + alreadyLoaded.Count > 0,
                    loaded,
                    alreadyLoaded = alreadyLoaded.Count > 0 ? alreadyLoaded : null,
                    unknown = unknown.Count > 0 ? unknown : null,
                    hint = loaded.Count > 0
                        ? "Araçlar yüklendi; tanımlarıyla birlikte artık kullanılabilir."
                        : alreadyLoaded.Count > 0
                            ? "Araçlar zaten yüklü; tanımlarına göre çağır."
                            : "Listelenen araç adlarından birini yaz. Kapalı kaynağın araçları için önce kaynağı aç."
                },
                ModelJsonOptions)
        };

    /// <summary>Model tanımını görmeden katalogdaki aracı çağırdı: araç yüklenir, model tanımına göre yeniden çağırır.</summary>
    internal static NebimToolExecutionResponse BuildCalledBeforeLoad(string toolName)
        => new(false, toolName, toolName, RouteType, string.Empty, null, null,
            $"'{toolName}' aracı şimdi yüklendi ama tanımını görmeden çağırdın. Tanımı sıradaki adımda gelecek; argümanları ona göre yazıp yeniden çağır.");
}
