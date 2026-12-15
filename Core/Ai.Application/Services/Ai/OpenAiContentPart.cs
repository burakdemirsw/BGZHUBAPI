using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// Responses API content part — metin, görsel veya belge (PDF) için.
/// </summary>
public class OpenAiContentPart
{
    /// <summary>"input_text", "input_image" veya "input_file"</summary>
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

    /// <summary>Belgenin adı (input_file için)</summary>
    [JsonPropertyName("filename")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FileName { get; set; }

    /// <summary>Belgenin içeriği: "data:application/pdf;base64,..." (input_file için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FileData { get; set; }
}
