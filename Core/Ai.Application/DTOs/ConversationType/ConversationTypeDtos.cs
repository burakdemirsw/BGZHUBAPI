using System;

namespace Ai.Application.DTOs.ConversationType;

public record ConversationTypeResponse(
    Guid Id,
    string ConversationTypeCode,
    string? ConversationTypeDescription,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationTypeRequest(
    string ConversationTypeCode,
    string? ConversationTypeDescription);

public record UpdateConversationTypeRequest(
    string ConversationTypeCode,
    string? ConversationTypeDescription,
    bool IsActive);
