using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// Responses API content part — metin veya görsel için.
/// </summary>
public class OpenAiContentPart
{
    /// <summary>"input_text" veya "input_image"</summary>
    public string Type { get; set; } = "input_text";

    /// <summary>Metin içeriği (input_text için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }

    /// <summary>Resim URL'i (input_image için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImageUrl { get; set; }

    /// <summary>Resim detay seviyesi: "low", "high", "auto", "original"</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Detail { get; set; }
}
