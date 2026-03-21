using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.DTOs.Common;

namespace Application.Services
{
    /// <summary>
    /// AiMessage CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IAiMessageService
    {
        Task<PagedResult<AiMessageResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiMessageResponse> GetByIdAsync(Guid id);
        Task<List<AiMessageResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<AiMessageResponse> CreateAsync(CreateAiMessageRequest request);
        Task UpdateAsync(Guid id, UpdateAiMessageRequest request);
        Task DeleteAsync(Guid id);
    }
}
