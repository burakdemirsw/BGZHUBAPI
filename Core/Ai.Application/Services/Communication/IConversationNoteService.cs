using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationNote;

namespace Ai.Application.Services
{
    public interface IConversationNoteService
    {
        Task<PagedResult<ConversationNoteResponse>> GetPagedAsync(PaginationRequest request);
        Task<ConversationNoteResponse> GetByIdAsync(Guid id);
        Task<List<ConversationNoteResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<ConversationNoteResponse>> GetByUserIdAsync(Guid userId);
        Task<ConversationNoteResponse> CreateAsync(CreateConversationNoteRequest request);
        Task UpdateAsync(Guid id, UpdateConversationNoteRequest request);
        Task DeleteAsync(Guid id);
    }
}
