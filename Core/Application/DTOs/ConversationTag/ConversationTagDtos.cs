using System;

namespace Application.DTOs.ConversationTag;

public record ConversationTagResponse(
    Guid Id,
    Guid ConversationId,
    Guid TagId,
    DateTime CreatedDate);

public record CreateConversationTagRequest(
    Guid ConversationId,
    Guid TagId);
