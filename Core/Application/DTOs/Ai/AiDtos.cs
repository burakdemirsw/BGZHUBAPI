using System;

namespace Application.DTOs.Ai;

// ══════════════════════════════════════
//  AI KNOWLEDGE
// ══════════════════════════════════════

public record AiKnowledgeResponse(
    Guid Id,
    Guid AssistantId,
    string Prop,
    string Value,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiKnowledgeRequest(
    Guid AssistantId,
    string Prop,
    string Value);

public record UpdateAiKnowledgeRequest(
    Guid AssistantId,
    string Prop,
    string Value);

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
