using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI Responses API input item.
/// Regular mesaj (role + content), function_call ve function_call_output için kullanılır.
/// </summary>
public class OpenAiInputItem
{
    /// <summary>Mesaj rolü: "user", "assistant", "system", "developer"</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; set; }

    /// <summary>Mesaj içeriği: string veya OpenAiContentPart listesi</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Content { get; set; }

    /// <summary>Item tipi: "function_call" veya "function_call_output"</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    /// <summary>Function call ID — function_call ve function_call_output arasında eşleşme sağlar</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CallId { get; set; }

    /// <summary>Fonksiyon adı (function_call için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>Fonksiyon argümanları JSON string (function_call için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Arguments { get; set; }

    /// <summary>Fonksiyon çıktısı JSON string (function_call_output için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Output { get; set; }
}
