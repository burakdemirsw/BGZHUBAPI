using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AiAssistant;

namespace Application.Services
{
    /// <summary>
    /// AI Assistant CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IAiAssistantService
    {
        Task<List<AiAssistantResponse>> GetAllAsync();
        Task<AiAssistantResponse> GetByIdAsync(Guid id);
        Task<List<AiAssistantResponse>> GetByUserIdAsync(Guid userId);
        Task<List<AiAssistantResponse>> GetActiveByUserIdAsync(Guid userId);
        Task<AiAssistantResponse?> GetByUserIdAndSlugAsync(Guid userId, string slug);
        Task<AiAssistantResponse> CreateAsync(CreateAiAssistantRequest request);
        Task UpdateAsync(Guid id, UpdateAiAssistantRequest request);
        Task DeleteAsync(Guid id);
        Task ToggleActiveAsync(Guid id);
    }
}
