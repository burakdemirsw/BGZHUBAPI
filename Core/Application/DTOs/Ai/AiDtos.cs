using System;

namespace Application.DTOs.Ai;

// ══════════════════════════════════════
//  AI KNOWLEDGE TYPE
// ══════════════════════════════════════

public record AiKnowledgeTypeResponse(
    Guid Id,
    string Type,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiKnowledgeTypeRequest(string Type);

public record UpdateAiKnowledgeTypeRequest(string Type, bool IsBlocked);

// ══════════════════════════════════════
//  AI KNOWLEDGE
// ══════════════════════════════════════
public record AiKnowledgeResponse(Guid Id,Guid CompanyId,Guid UserId,Guid AiAssistantId,Guid? IntegrationUserId,string? IntegrationDescription,Guid? AiKnowledgeTypeId,string? KnowledgeTypeName,string Prop,string Value,string? ShortDescription,DateTime CreatedDate,DateTime UpdatedDate);

public record CreateAiKnowledgeRequest(Guid CompanyId,Guid UserId,Guid AiAssistantId,Guid? IntegrationUserId,Guid? AiKnowledgeTypeId,string Prop,string Value,string? ShortDescription);

public record UpdateAiKnowledgeRequest(Guid CompanyId,Guid UserId,Guid AiAssistantId,Guid? IntegrationUserId,Guid? AiKnowledgeTypeId,string Prop,string Value,string? ShortDescription);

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



