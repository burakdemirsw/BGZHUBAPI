using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Segment;

namespace Application.Services
{
    /// <summary>
    /// ConversationSegment işlemleri için servis arayüzü.
    /// </summary>
    public interface IConversationSegmentService
    {
        Task<PagedResult<ConversationSegmentResponse>> GetPagedAsync(PaginationRequest request);
        Task<List<ConversationSegmentResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<ConversationSegmentResponse>> GetBySegmentIdAsync(Guid segmentId);
        Task<ConversationSegmentResponse> AddConversationToSegmentAsync(AddConversationToSegmentRequest request);
        Task AddConversationsToSegmentAsync(AddConversationsToSegmentRequest request);
        Task RemoveConversationFromSegmentAsync(Guid conversationId, Guid segmentId);
        Task RemoveAllConversationsFromSegmentAsync(Guid segmentId);
        Task RemoveAllSegmentsFromConversationAsync(Guid conversationId);
    }
}
