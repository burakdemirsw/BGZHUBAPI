using System;

namespace Application.DTOs.Segment
{
    public record SegmentResponse(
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

    public record CreateSegmentRequest(
        Guid UserId,
        Guid CompanyId,
        string Name,
        string? Description,
        string? ColorCode
    );

    public record UpdateSegmentRequest(
        string Name,
        string? Description,
        string? ColorCode,
        bool IsBlocked
    );
}
