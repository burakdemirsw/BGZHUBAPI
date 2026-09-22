using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// Responses API tool tanımı. name/description/parameters doğrudan tool objesinde yer alır.
/// </summary>
public class OpenAiTool
{
    public string Type { get; set; } = "function";
    public string Name { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OpenAiFunctionParameters? Parameters { get; set; }
}
