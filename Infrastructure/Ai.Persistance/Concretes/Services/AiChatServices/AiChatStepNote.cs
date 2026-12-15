#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Adımın ekranda görünen açıklaması: her araca eklenen zorunlu alanla modele yazdırılır, ayrı bir model çağrısı yapılmaz.
/// Alan araç çalışmadan ve kayda yazılmadan önce argümanlardan çıkarılır; araçlar onu bilmez.
/// </summary>
internal static class AiChatStepNote
{
    internal const string ArgumentName = "step_note";

    private static readonly OpenAiPropertyDefinition Definition = new() { Type = "string", Description = "Adım metni (ADIMLAR kuralına göre)." };

    internal const string Instruction =
        "ADIMLAR: Kullanıcı çalışırken attığın adımları canlı izler.\n" +
        "- Her araç çağrısında " + ArgumentName + " alanına ne yaptığını 3-8 kelimeyle, kullanıcının diliyle yaz (ör. \"Dünkü siparişler alınıyor\"). Araç adı, kod, teknik terim ve ID yazma.\n" +
        "- Birden çok adım gereken soruda araç çağırmadan önce ne bulduğunu ve sırada ne yapacağını tek kısa cümleyle yaz (ör. \"Siparişleri buldum, şimdi iadelere bakıyorum.\"). Tek adımlık soruda yazma.\n" +
        "- Bu cümleler ayrıca gösterilir; son cevabında adımları yeniden anlatma.";

    /// <summary>Aracın adım açıklaması da isteyen kopyası; araç tanımları paylaşıldığı için kendisi değiştirilmez.</summary>
    internal static OpenAiTool AddTo(OpenAiTool tool)
    {
        var properties = new Dictionary<string, OpenAiPropertyDefinition> { [ArgumentName] = Definition };
        foreach (var (name, definition) in tool.Parameters?.Properties ?? [])
            properties.TryAdd(name, definition);

        return new OpenAiTool
        {
            Type = tool.Type,
            Name = tool.Name,
            Description = tool.Description,
            Parameters = new OpenAiFunctionParameters
            {
                Type = tool.Parameters?.Type ?? "object",
                Properties = properties,
                Required = [ArgumentName, .. (tool.Parameters?.Required ?? []).Where(name => name != ArgumentName)]
            }
        };
    }

    /// <summary>Argümanları adım açıklamasından ayırır; okunamayan argüman olduğu gibi döner.</summary>
    internal static (string? ArgumentsJson, string? Note) Split(string? argumentsJson)
    {
        // Çoğu eski kayıtta ve argümansız çağrıda alan yoktur
        if (argumentsJson is null || !argumentsJson.Contains(ArgumentName, StringComparison.Ordinal))
            return (argumentsJson, null);

        try
        {
            if (JsonNode.Parse(argumentsJson) is not JsonObject arguments || !arguments.Remove(ArgumentName, out var note))
                return (argumentsJson, null);

            var text = note is JsonValue value && value.TryGetValue<string>(out var noteText) ? noteText.Trim() : null;
            return (arguments.ToJsonString(JsonOptions), string.IsNullOrEmpty(text) ? null : text);
        }
        catch (JsonException)
        {
            return (argumentsJson, null);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
