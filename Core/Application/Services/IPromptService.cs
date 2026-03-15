using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Prompt;

namespace Application.Services
{
    public interface IPromptService
    {
        Task<List<PromptResponse>> GetAllAsync();
        Task<PromptResponse> GetByIdAsync(Guid id);
        Task<List<PromptResponse>> GetByAiAssistantIdAsync(Guid aiAssistantId);
        Task<PromptResponse> CreateAsync(CreatePromptRequest request);
        Task UpdateAsync(Guid id, UpdatePromptRequest request);
        Task DeleteAsync(Guid id);
    }
}
