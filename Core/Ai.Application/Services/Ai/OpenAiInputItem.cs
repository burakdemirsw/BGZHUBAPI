using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI Responses API input item.
/// Regular mesaj (role + content), function_call, function_call_output, reasoning ve web_search_call için kullanılır.
/// </summary>
public class OpenAiInputItem
{
    /// <summary>Modelin düşünme kaydı; tool döngüsünde sonraki çağrıya aynen geri verilir.</summary>
    public const string ReasoningType = "reasoning";

    /// <summary>OpenAI'ın yaptığı internet araması; düşünme kaydıyla birlikte sonraki çağrıya aynen geri verilir.</summary>
    public const string WebSearchCallType = "web_search_call";

    /// <summary>Sağlayıcının verdiği kayıt kimliği; yalnız düşünme kaydıyla birlikte geri verilen kayıtlarda dolu.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    /// <summary>Mesaj rolü: "user", "assistant", "system", "developer"</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; set; }

    /// <summary>Mesaj içeriği: string veya OpenAiContentPart listesi</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Content { get; set; }

    /// <summary>Item tipi: "function_call", "function_call_output", "reasoning" veya "web_search_call"</summary>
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

    /// <summary>Aramanın durumu (web_search_call için)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; set; }

    /// <summary>Aranan metin ya da açılan sayfa (web_search_call için; sağlayıcıdan geldiği gibi)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Action { get; set; }

    /// <summary>
    /// Claude'un araç çağrılı yanıtının ham içerik blokları (reasoning için). Yalnız Claude'a, değiştirilmeden geri verilir;
    /// diğer sağlayıcıların isteğine yazılmaz.
    /// </summary>
    [JsonIgnore]
    public string? ProviderContentJson { get; set; }

    /// <summary>
    /// Yanıttan sonra talimat ya da araç listesi değişti (yeni veri kaynağı açıldı): Claude o yanıtın düşünme bloklarını artık
    /// kabul etmez, yanıt onlarsız geri verilir.
    /// </summary>
    [JsonIgnore]
    public bool IsThinkingExpired { get; set; }

    /// <summary>
    /// Soru sürerken araç seti değişti (kaynak açıldı, araç yüklendi). Doluysa kayıt bir sistem mesajıdır (<see cref="Role"/>
    /// "system", <see cref="Content"/> yeni talimat). Claude'a araç listesi ve talimat değiştirilmeden bu mesajla verilir (istemin
    /// başı ve önbelleği korunur); diğer sağlayıcılara araçlar güncel listeyle, metin sistem mesajıyla gider.
    /// </summary>
    [JsonIgnore]
    public AiToolChange? ToolChange { get; set; }
}

/// <summary>Soru sürerken modele eklenen ya da tanımı değişen araçlar ve kaldırılanlar.</summary>
public sealed record AiToolChange(IReadOnlyList<OpenAiTool> Added, IReadOnlyList<string> Removed)
{
    public bool IsEmpty => Added.Count == 0 && Removed.Count == 0;
}
