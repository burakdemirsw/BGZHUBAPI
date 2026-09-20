using System;

namespace Ai.Application.DTOs.ConversationTag;

public record ConversationTagResponse(
    Guid Id,
    Guid ConversationId,
    Guid TagId,
    Guid CompanyId,
    DateTime CreatedDate);

public record CreateConversationTagRequest(
    Guid ConversationId,
    Guid TagId,
    Guid CompanyId);
