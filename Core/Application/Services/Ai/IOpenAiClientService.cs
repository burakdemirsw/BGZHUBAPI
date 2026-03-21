using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Services;

/// <summary>
/// OpenAI API ile iletişim kuran istemci servisi.
/// </summary>
public interface IOpenAiClientService
{
    /// <summary>
    /// OpenAI Chat Completions API'sine istek gönderir ve sonucu loglar.
    /// </summary>
    Task<OpenAiCallResult> SendChatCompletionAsync(
        string apiKey,
        List<OpenAiChatMessage> messages,
        decimal? temperature = null,
        decimal? topP = null,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null);
}

/// <summary>
/// OpenAI isteğinin loglanması için gerekli bağlam bilgileri.
/// </summary>
public record AiRequestLogContext(
    Guid CompanyId,
    Guid? UserId = null,
    Guid? ConversationId = null,
    Guid? AssistantId = null);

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
/// OpenAI mesaj modeli. String content veya multimodal content array destekler.
/// </summary>
public class OpenAiChatMessage
{
    public string Role { get; set; } = "";

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public object? Content { get; set; }

    public List<OpenAiToolCall>? ToolCalls { get; set; }
    public string? ToolCallId { get; set; }
}

/// <summary>
/// OpenAI Vision API için content part.
/// </summary>
public class OpenAiContentPart
{
    public string Type { get; set; } = "text";

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; set; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OpenAiImageUrl? ImageUrl { get; set; }
}

public class OpenAiImageUrl
{
    public string Url { get; set; } = "";
    public string Detail { get; set; } = "auto";
}

public class OpenAiTool
{
    public string Type { get; set; } = "function";
    public OpenAiFunction? Function { get; set; }
}

public class OpenAiFunction
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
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
    public string? Description { get; set; }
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
