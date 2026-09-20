using System;

namespace Ai.Application.DTOs.ConversationListDescription
{
    public record ConversationListDescriptionResponse(
        Guid Id,
        Guid UserId,
        Guid CompanyId,
        string Name,
        string? Description,
        string? ColorCode,
        bool IsBlocked,
        DateTime CreatedDate,
        DateTime UpdatedDate,
        int ConversationCount
    );

    public record CreateConversationListDescriptionRequest(
        Guid UserId,
        Guid CompanyId,
        string Name,
        string? Description,
        string? ColorCode
    );

    public record UpdateConversationListDescriptionRequest(
        string Name,
        string? Description,
        string? ColorCode,
        bool IsBlocked
    );
}
