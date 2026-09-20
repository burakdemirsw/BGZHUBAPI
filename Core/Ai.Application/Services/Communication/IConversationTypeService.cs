using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationType;

namespace Ai.Application.Services
{
    public interface IConversationTypeService
    {
        Task<PagedResult<ConversationTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<ConversationTypeResponse> GetByIdAsync(Guid id);
        Task<ConversationTypeResponse> CreateAsync(CreateConversationTypeRequest request);
        Task UpdateAsync(Guid id, UpdateConversationTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
