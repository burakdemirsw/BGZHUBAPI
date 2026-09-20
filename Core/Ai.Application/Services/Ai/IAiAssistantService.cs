using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.AiAssistant;

namespace Ai.Application.Services
{
    public interface IAiAssistantService
    {
        Task<PagedResult<AiAssistantResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiAssistantResponse> GetByIdAsync(Guid id);
        Task<List<AiAssistantResponse>> GetByUserIdAsync(Guid userId);
        Task<List<AiAssistantResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<AiAssistantResponse> CreateAsync(CreateAiAssistantRequest request);
        Task UpdateAsync(Guid id, UpdateAiAssistantRequest request);
        Task DeleteAsync(Guid id);
    }
}
