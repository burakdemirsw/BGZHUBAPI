using System.Collections.Generic;
using Ai.Application.Services;

namespace Ai.Application.DTOs.Ai;

// NVIDIA NIM OpenAI uyumlu Chat Completions sözleşmesi. Aynı record'lar hem API gövdesi (camelCase)
// hem NVIDIA wire formatı (NvidiaService snake_case serialize eder) olarak kullanılır.
// Referans: https://docs.api.nvidia.com/nim/reference/qwen-qwen3-next-80b-a3b-instruct-infer

// ══════════════════════════════════════
//  CHAT COMPLETION
// ══════════════════════════════════════

/// <summary>
/// NVIDIA chat completion isteği. Model boşsa sağlayıcının en yüksek öncelikli AiModels kaydı kullanılır;
/// MaxTokens boşsa modelin output_token_limit ayarı (AiModelSettings) uygulanır. Stream desteklenmez.
/// </summary>
public record NvidiaChatCompletionRequest(
    List<NvidiaChatMessage> Messages,
    string? Model = null,
    List<NvidiaTool>? Tools = null,
    string? ToolChoice = null,
    decimal? Temperature = null,
    decimal? TopP = null,
    int? MaxTokens = null,
    decimal? FrequencyPenalty = null,
    decimal? PresencePenalty = null,
    List<string>? Stop = null);

/// <summary>
/// Chat mesajı. Role: system, user, assistant veya tool.
/// </summary>
public record NvidiaChatMessage(
    string Role,
    string? Content,
    List<NvidiaToolCall>? ToolCalls = null,
    string? ToolCallId = null);

public record NvidiaToolCall(string? Id, string? Type, NvidiaFunctionCall? Function);

/// <summary>
/// Arguments, OpenAI chat completions sözleşmesindeki gibi JSON string'dir.
/// </summary>
public record NvidiaFunctionCall(string? Name, string? Arguments);

public record NvidiaTool(string Type, NvidiaFunctionDefinition Function);

public record NvidiaFunctionDefinition(string Name, string? Description, OpenAiFunctionParameters? Parameters);

public record NvidiaChatCompletionResponse(
    string? Id,
    string? Model,
    long? Created,
    List<NvidiaChatChoice>? Choices,
    NvidiaUsage? Usage);

public record NvidiaChatChoice(int Index, NvidiaChatMessage? Message, string? FinishReason);

public record NvidiaUsage(int? PromptTokens, int? CompletionTokens, int? TotalTokens);

/// <summary>
/// Chat completion çağrısının ham HTTP bilgisiyle sonucu. Exception fırlatmaz; AI chat akışı
/// loglama ve model fallback kararını bu bilgilerle verir. StatusCode null ise HTTP isteği atılmamıştır.
/// CostUsd, modelin input_price/output_price ayarlarından (AiModelSettings, 1M token başına USD) hesaplanır; fiyat yoksa null.
/// </summary>
public record NvidiaChatCompletionResult(
    bool IsSuccess,
    int? StatusCode,
    string? Error,
    NvidiaChatCompletionResponse? Response,
    string? ApiUrl,
    string? RequestBody,
    string? ResponseBody,
    long DurationMs,
    decimal? CostUsd = null);

// ══════════════════════════════════════
//  MODELS
// ══════════════════════════════════════

/// <summary>
/// NVIDIA model kataloğu kaydı. IsRegistered, model kodunun sağlayıcının AiModels kayıtlarında olup olmadığını gösterir.
/// </summary>
public record NvidiaModelResponse(string Id, string? OwnedBy, long? Created, bool IsRegistered = false);
