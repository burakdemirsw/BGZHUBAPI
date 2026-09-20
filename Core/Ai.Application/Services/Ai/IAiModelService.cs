using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.AiModel;

namespace Ai.Application.Services
{
    public interface IAiModelService
    {
        Task<PagedResult<AiModelResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiModelResponse> GetByIdAsync(Guid id);
        Task<List<AiModelResponse>> GetByProviderIdAsync(Guid providerId);
        Task<AiModelResponse> GetByModelCodeAsync(string modelCode);
        Task<AiModelResponse> CreateAsync(CreateAiModelRequest request);
        Task UpdateAsync(Guid id, UpdateAiModelRequest request);
        Task DeleteAsync(Guid id);
    }
}
