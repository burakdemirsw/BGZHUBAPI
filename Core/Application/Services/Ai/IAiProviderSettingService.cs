using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AiProviderSetting;

namespace Application.Services
{
    public interface IAiProviderSettingService
    {
        Task<PagedResult<AiProviderSettingResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiProviderSettingResponse> GetByIdAsync(Guid id);
        Task<List<AiProviderSettingResponse>> GetByProviderIdAsync(Guid providerId);
        Task<List<AiProviderSettingResponse>> GetBySettingIdAsync(Guid settingId);
        Task<AiProviderSettingResponse> CreateAsync(CreateAiProviderSettingRequest request);
        Task UpdateAsync(Guid id, UpdateAiProviderSettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
