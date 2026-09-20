using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
using Ai.Application.DTOs.Ai;
using Domain.Entities;
using Ai.Domain.Entities;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI API ile iletişim kuran istemci servisi.
/// </summary>
public interface IOpenAiClientService
{
    /// <summary>
    /// Sohbet isteğini LLM sağlayıcısına gönderir ve sonucu loglar.
    /// aiProviderId verilirse istemci (OpenAI/Ollama/NVIDIA) AiProviders.FirmDescription'dan çözülür ve ayarlar o sağlayıcının
    /// AiProviderSettings kayıtlarından okunur; verilmezse veya tanınmazsa AiChatLlm:Provider kullanılır.
    /// Ayarlar önbelleklenir; global LLM eşzamanlılık limiti uygulanır.
    /// </summary>
    Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prompt listesi, chat geçmişi ve yeni mesajı OpenAI Responses API formatına dönüştürür.
    /// chatHistory, bu turda yanıtlanacak kullanıcı mesajlarını içermemelidir; newMessage ayrıca eklenir.
    /// </summary>
    (string? Instructions, List<OpenAiInputItem> Input) BuildOpenAiMessages(
        List<Prompt> prompts,
        List<ChatHistoryItem> chatHistory,
        string newMessage,
        string? newMessageFile = null,
        string? newMessageFileType = null);
}

/// <summary>
/// OpenAI isteğinin loglanması için gerekli bağlam bilgileri.
/// </summary>
public record AiRequestLogContext(
    Guid CompanyId,
    Guid? UserId = null,
    Guid? ConversationId = null,
    Guid? AssistantId = null,
    string? Provider = null,
    bool IsFallbackAttempt = false,
    string? FallbackFromProvider = null);

/// <summary>
/// OpenAI API çağrı sonucu.
/// </summary>
public record OpenAiCallResult(
    bool Success,
    string? Response,
    string? Error,
    string? Model,
    string? ResponseId,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    List<OpenAiToolCall>? ToolCalls);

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

public class OpenAiFunctionParameters
{
    public string Type { get; set; } = "object";
    public Dictionary<string, OpenAiPropertyDefinition>? Properties { get; set; }
    public List<string>? Required { get; set; }
}

public class OpenAiPropertyDefinition
{
    public string Type { get; set; } = "string";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Format { get; set; }

    public string? Description { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Enum { get; set; }

    /// <summary>array type için eleman şemAsı</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OpenAiPropertyDefinition? Items { get; set; }

    /// <summary>object type için iç property'ler</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, OpenAiPropertyDefinition>? Properties { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Required { get; set; }
}

public class OpenAiToolCall
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public OpenAiFunctionCall? Function { get; set; }
}

public class OpenAiFunctionCall
{
    public string? Name { get; set; }
    public string? Arguments { get; set; }
}
