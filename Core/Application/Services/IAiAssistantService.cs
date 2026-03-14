using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AiAssistant;

namespace Application.Services
{
    public interface IAiAssistantService
    {
        Task<List<AiAssistantResponse>> GetAllAsync();
        Task<AiAssistantResponse> GetByIdAsync(Guid id);
        Task<List<AiAssistantResponse>> GetByUserIdAsync(Guid userId);
        Task<AiAssistantResponse> CreateAsync(CreateAiAssistantRequest request);
        Task UpdateAsync(Guid id, UpdateAiAssistantRequest request);
        Task DeleteAsync(Guid id);
    }
}
