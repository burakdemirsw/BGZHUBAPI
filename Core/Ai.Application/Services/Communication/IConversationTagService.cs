using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationTag;

namespace Ai.Application.Services
{
    public interface IConversationTagService
    {
        Task<PagedResult<ConversationTagResponse>> GetPagedAsync(PaginationRequest request);
        Task<ConversationTagResponse> GetByIdAsync(Guid id);
        Task<List<ConversationTagResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<ConversationTagResponse>> GetByTagIdAsync(Guid tagId);
        Task<ConversationTagResponse> CreateAsync(CreateConversationTagRequest request);
        Task DeleteAsync(Guid id);
    }
}
