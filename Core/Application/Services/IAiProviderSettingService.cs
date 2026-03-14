using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.AiProviderSetting;

namespace Application.Services
{
    public interface IAiProviderSettingService
    {
        Task<List<AiProviderSettingResponse>> GetAllAsync();
        Task<AiProviderSettingResponse> GetByIdAsync(Guid id);
        Task<List<AiProviderSettingResponse>> GetByProviderIdAsync(Guid providerId);
        Task<List<AiProviderSettingResponse>> GetBySettingIdAsync(Guid settingId);
        Task<AiProviderSettingResponse> CreateAsync(CreateAiProviderSettingRequest request);
        Task UpdateAsync(Guid id, UpdateAiProviderSettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
