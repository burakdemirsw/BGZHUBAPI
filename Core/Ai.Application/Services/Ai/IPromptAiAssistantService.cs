using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.PromptAiAssistant;

namespace Ai.Application.Services
{
    public interface IPromptAiAssistantService
    {
        Task<PagedResult<PromptAiAssistantResponse>> GetPagedAsync(PaginationRequest request);
        Task<PromptAiAssistantResponse> GetByIdAsync(Guid id);
        Task<List<PromptAiAssistantResponse>> GetByPromptIdAsync(Guid promptId);
        Task<List<PromptAiAssistantResponse>> GetByAiAssistantIdAsync(Guid aiAssistantId);
        Task<PromptAiAssistantResponse> CreateAsync(CreatePromptAiAssistantRequest request);
        Task UpdateAsync(Guid id, UpdatePromptAiAssistantRequest request);
        Task DeleteAsync(Guid id);
    }
}
