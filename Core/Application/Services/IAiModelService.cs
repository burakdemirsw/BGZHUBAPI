using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AiModel;

namespace Application.Services
{
    public interface IAiModelService
    {
        Task<List<AiModelResponse>> GetAllAsync();
        Task<AiModelResponse> GetByIdAsync(Guid id);
        Task<List<AiModelResponse>> GetByProviderIdAsync(Guid providerId);
        Task<AiModelResponse> GetByModelCodeAsync(string modelCode);
        Task<AiModelResponse> CreateAsync(CreateAiModelRequest request);
        Task UpdateAsync(Guid id, UpdateAiModelRequest request);
        Task DeleteAsync(Guid id);
    }
}
