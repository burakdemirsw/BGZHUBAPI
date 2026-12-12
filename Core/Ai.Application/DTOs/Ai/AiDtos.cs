using System;

namespace Ai.Application.DTOs.Ai;

// ══════════════════════════════════════
//  AI MESSAGE
// ══════════════════════════════════════

public record AiMessageResponse(
    Guid Id,
    Guid? MessageId,
    Guid? AssistantId,
    Guid ConversationId,
    string Role,
    string? MessageText,
    string? ToolName,
    string? ToolArgs,
    string? ResponseId,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    string? Source,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiMessageRequest(
    Guid? MessageId,
    Guid? AssistantId,
    Guid ConversationId,
    string Role,
    string? MessageText,
    string? ToolName,
    string? ToolArgs,
    string? ResponseId,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    string? Source);

public record UpdateAiMessageRequest(
    Guid? MessageId,
    Guid? AssistantId,
    Guid ConversationId,
    string Role,
    string? MessageText,
    string? ToolName,
    string? ToolArgs,
    string? ResponseId,
    int? InputTokens,
    int? OutputTokens,
    int? TotalTokens,
    decimal? CostUsd,
    string? Source);



