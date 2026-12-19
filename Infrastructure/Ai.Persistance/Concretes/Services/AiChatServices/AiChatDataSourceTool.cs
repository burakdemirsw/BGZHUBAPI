#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Modelin soruya göre veri kaynağı (eklenti) açtığı araç. Bütün eklentilerin araçlarını her soruda sunmak isteği şişirir;
/// model önce kaynağı açar, araçları bir sonraki istekte gelir.
/// </summary>
internal static class AiChatDataSourceTool
{
    internal const string ToolName = "open_data_source";
    internal const int MaxOpenSources = 5;

    private const string SourceArgument = "source";
    private const string RouteType = "data_source";

    private static readonly JsonSerializerOptions ModelJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static bool IsOpenTool(string? toolName) => ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Aracın tanımı; kaynak yoksa null. Kaynak listesi soru boyunca aynı kalır (açık kaynak da listededir): tanım değişirse
    /// istemin önbelleği boşa gider.
    /// </summary>
    internal static OpenAiTool? GetTool(IReadOnlyList<AiChatExtensionInfo> usableExtensions)
        => usableExtensions.Count == 0
            ? null
            : new OpenAiTool
            {
                Name = ToolName,
                Description = "Firmanın bağlı bir veri kaynağını (pazaryeri, web sitesi, kargo, ERP) açar; kaynağın araçları bir sonraki adımda kullanılabilir. "
                    + "Çok araçlı kaynakta araçlar adı ve kısa açıklamasıyla listelenir, gerekenleri " + AiChatToolCatalog.ToolName + " ile yüklersin. "
                    + "Birkaç kaynak gerekiyorsa hepsini aynı anda ayrı çağrılarla aç.",
                Parameters = new OpenAiFunctionParameters
                {
                    Properties = new Dictionary<string, OpenAiPropertyDefinition>
                    {
                        [SourceArgument] = new() { Type = "string", Description = "Kaynağın kodu.", Enum = usableExtensions.Select(extension => extension.Code).ToList() }
                    },
                    Required = [SourceArgument]
                }
            };

    /// <param name="selectedExtensions">Kullanıcının bu soruda @ ile seçtikleri; seçmediyse boş.</param>
    /// <param name="hasReportTool">Kaynakları açmadan birleştirebilen rapor aracı var.</param>
    /// <param name="isReportToolLoaded">Rapor aracının tanımı verildi; değilse önce yüklenmesi gerekir.</param>
    internal static string BuildInstruction(
        IReadOnlyList<AiChatExtensionInfo> usableExtensions,
        IReadOnlyList<AiChatExtensionInfo> openExtensions,
        IReadOnlyList<AiChatExtensionInfo> selectedExtensions,
        bool hasReportTool,
        bool isReportToolLoaded)
    {
        if (usableExtensions.Count == 0)
            return "VERİ KAYNAKLARI: Firmanın bağlı veri kaynağı yok. Firma verisi (sipariş, ürün, stok…) sorulursa önce Eklentiler ekranından bağlantı kurulması gerektiğini söyle.";

        var openIds = openExtensions.Select(extension => extension.ExtensionId).ToHashSet();
        var lines = new List<string> { "VERİ KAYNAKLARI: Firmanın bağlı kaynakları:" };
        lines.AddRange(usableExtensions.Select(extension =>
            $"- {extension.Code}: {Describe(extension)}{(openIds.Contains(extension.ExtensionId) ? " (açık)" : string.Empty)}"));

        lines.Add("Kaynaklar ve araçlar her soruda yeniden kurulur: önceki cevabında bir aracın ya da kaynağın kullanılamadığını söylemiş olsan da bu soruda yukarıdaki listeye ve sana sunulan araçlara bak.");
        if (selectedExtensions.Count > 0)
            lines.Add($"Kullanıcı bu soruda şu kaynakları seçti: {string.Join(", ", selectedExtensions.Select(extension => extension.Name))}. Soru başka bir kaynağı açıkça gerektirmedikçe yalnız bunları kullan.");
        if (usableExtensions.Count == openExtensions.Count)
            return string.Join("\n", lines);

        lines.Add($"Soruya gereken kaynak kapalıysa {ToolName} ile aç. Hangi kaynağa bakılacağını sorudan ve önceki mesajlardan anla; kullanıcıya kaynak sorma, \"@\" ile seçmesini isteme. " +
            "Firma verisi gerektirmeyen soruda kaynak açma. Kapalı kaynağın araçları sana görünmez: istenen işlemin (ör. stok ya da fiyat güncelleme) yapılamadığını o kaynağı açmadan söyleme.");
        lines.Add(!hasReportTool
            ? "Soru kaynak söylemiyorsa konuyla ilgili kaynakların hepsine bak ve sonucu kaynağa göre ayır."
            : isReportToolLoaded
                ? "Soru kaynak söylemeden genel satış, sipariş, stok toplamı ya da karşılaştırması istiyorsa kaynakları tek tek açma, create_report ile hepsini birleştir; tek kaydı ararken kaynakları aç."
                : $"Soru kaynak söylemeden genel satış, sipariş, stok toplamı ya da karşılaştırması istiyorsa kaynakları tek tek açma, create_report'u {AiChatToolCatalog.ToolName} ile yükleyip hepsini birleştir; tek kaydı ararken kaynakları aç.");
        return string.Join("\n", lines);
    }

    /// <summary>İstenen kaynağın kodu; istek okunamıyorsa null.</summary>
    internal static string? ReadSource(string? argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(SourceArgument, out var source)
                && source.ValueKind == JsonValueKind.String
                    ? source.GetString()?.Trim()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static AiChatExtensionInfo? Find(IReadOnlyList<AiChatExtensionInfo> extensions, string? code)
        => extensions.FirstOrDefault(extension => string.Equals(extension.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <param name="catalog">Kaynağın tanımı verilmemiş araçları; model gerekenleri yükler.</param>
    // ResponseJson boş bırakılır: aynı turda çizilecek bir liste varsa ekranda o kalır.
    internal static NebimToolExecutionResponse BuildOpened(AiChatOpenExtension extension, IReadOnlyList<AiChatCatalogEntry> catalog)
        => new(true, ToolName, ToolName, RouteType, string.Empty, null, null, null)
        {
            IsShownOnScreen = false,
            ModelResultJson = JsonSerializer.Serialize(
                new
                {
                    success = true,
                    source = extension.Info.Code,
                    name = extension.Info.Name,
                    tools = extension.Tools.Where(tool => extension.IsLoaded(tool.Name)).Select(tool => tool.Name),
                    catalog = catalog.Count > 0 ? AiChatToolCatalog.BuildLines(catalog) : null,
                    hint = extension.Tools.Count == 0
                        ? "Kaynak açıldı ama bu firmada kullanılabilecek aracı yok; bunu kullanıcıya söyle."
                        : catalog.Count > 0
                            ? $"Kaynak açıldı. catalog'daki araçların tanımı henüz verilmedi: gerekenleri {AiChatToolCatalog.ToolName} ile tek çağrıda yükle, sonra kullan."
                            : "Kaynak açıldı; araçları artık kullanılabilir."
                },
                ModelJsonOptions)
        };

    /// <summary>Model kapalı kaynağın aracını çağırdı, kaynak onun için açıldı: araç çalışmadı, tanımı sıradaki adımda gelir.</summary>
    internal static NebimToolExecutionResponse BuildOpenedForTool(string toolName, AiChatExtensionInfo extension)
        => new(false, toolName, toolName, RouteType, string.Empty, null, null,
            $"'{toolName}' aracı {extension.Name} kaynağında ve kaynak kapalıydı; kaynak şimdi açıldı, araç çalışmadı. "
            + "Tanımı sıradaki adımda gelecek: argümanları ona göre yazıp yeniden çağır. Kullanıcıya aracın kullanılamadığını söyleme.");

    internal static NebimToolExecutionResponse BuildFailure(string message)
        => new(false, ToolName, ToolName, RouteType, string.Empty, null, null, message);

    private static string Describe(AiChatExtensionInfo extension)
        => string.IsNullOrWhiteSpace(extension.CategoryName) ? extension.Name : $"{extension.Name} ({extension.CategoryName})";
}
