using System;

namespace Application.DTOs.Segment
{
    public record ConversationSegmentResponse(
        Guid Id,
        Guid ConversationId,
        Guid SegmentId,
        string? SegmentName,
        string? SegmentColorCode,
        DateTime CreatedDate
    );

    public record AddConversationToSegmentRequest(
        Guid ConversationId,
        Guid SegmentId
    );

    public record AddConversationsToSegmentRequest(
        Guid SegmentId,
        Guid[] ConversationIds
    );

    public record RemoveConversationFromSegmentRequest(
        Guid ConversationId,
        Guid SegmentId
    );
}
