using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AiProvider;

namespace Application.Services
{
    public interface IAiProviderService
    {
        Task<PagedResult<AiProviderResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiProviderResponse> GetByIdAsync(Guid id);
        Task<AiProviderResponse> CreateAsync(CreateAiProviderRequest request);
        Task UpdateAsync(Guid id, UpdateAiProviderRequest request);
        Task DeleteAsync(Guid id);
    }
}
