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
    List<OpenAiToolCall>? ToolCalls)
{
    /// <summary>İstekte yapılan ücretli internet araması; ücreti CostUsd'ye dahildir.</summary>
    public int WebSearchCount { get; init; }

    /// <summary>Model bu istekte internetten bir şey okudu.</summary>
    public bool HasWebContent { get; init; }

    /// <summary>Cevabın dayandığı internet sayfaları; metinde <c>[1]</c> diye anılırlar. Yoksa null.</summary>
    public List<AiAnswerSource>? Sources { get; init; }
}
