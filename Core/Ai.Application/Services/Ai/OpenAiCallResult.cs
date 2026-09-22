using System.Collections.Generic;

namespace Ai.Application.Services;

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
