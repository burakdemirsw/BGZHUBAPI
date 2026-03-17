using System;

namespace Application.DTOs.Segment
{
    public record CustomerSegmentResponse(
        Guid Id,
        Guid CustomerId,
        Guid SegmentId,
        string? SegmentName,
        string? SegmentColorCode,
        DateTime CreatedDate
    );

    public record AddCustomerToSegmentRequest(
        Guid CustomerId,
        Guid SegmentId
    );

    public record AddCustomersToSegmentRequest(
        Guid SegmentId,
        Guid[] CustomerIds
    );

    public record RemoveCustomerFromSegmentRequest(
        Guid CustomerId,
        Guid SegmentId
    );
}
