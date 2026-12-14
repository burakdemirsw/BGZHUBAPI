using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI Responses API input item.
/// Regular mesaj (role + content), function_call, function_call_output ve reasoning için kullanılır.
/// </summary>
public class OpenAiInputItem
{
    /// <summary>Modelin düşünme kaydı; tool döngüsünde sonraki çağrıya aynen geri verilir.</summary>
    public const string ReasoningType = "reasoning";

    /// <summary>Sağlayıcının verdiği kayıt kimliği; yalnız düşünme kaydıyla birlikte geri verilen kayıtlarda dolu.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    /// <summary>Mesaj rolü: "user", "assistant", "system", "developer"</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; set; }

    /// <summary>Mesaj içeriği: string veya OpenAiContentPart listesi</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Content { get; set; }

    /// <summary>Item tipi: "function_call", "function_call_output" veya "reasoning"</summary>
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

    /// <summary>Düşünme özeti (reasoning için; sağlayıcıdan geldiği gibi, yoksa boş dizi)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Summary { get; set; }

    /// <summary>Düşünmenin şifreli hâli (reasoning için); içeriği okunmaz, yalnız geri verilir</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EncryptedContent { get; set; }

    /// <summary>
    /// Claude'un araç çağrılı yanıtının ham içerik blokları (reasoning için). Yalnız Claude'a, değiştirilmeden geri verilir;
    /// diğer sağlayıcıların isteğine yazılmaz.
    /// </summary>
    [JsonIgnore]
    public string? ProviderContentJson { get; set; }
}
