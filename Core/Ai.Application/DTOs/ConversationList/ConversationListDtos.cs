using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.ConversationList
{
    public record ConversationListResponse(
        Guid Id,
        Guid ConversationId,
        Guid ListId,
        string? ListName,
        string? ListColorCode,
        DateTime CreatedDate
    );

    public record AddConversationToListRequest(
        Guid ConversationId,
        Guid ListId
    );

    public record AddConversationsToListRequest(
        Guid ListId,
        List<Guid> ConversationIds
    );
}
