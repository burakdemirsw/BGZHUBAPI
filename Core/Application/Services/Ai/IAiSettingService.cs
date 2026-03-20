using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.AiSetting;

namespace Application.Services
{
    public interface IAiSettingService
    {
        Task<PagedResult<AiSettingResponse>> GetPagedAsync(PaginationRequest request);
        Task<AiSettingResponse> GetByIdAsync(Guid id);
        Task<AiSettingResponse> CreateAsync(CreateAiSettingRequest request);
        Task UpdateAsync(Guid id, UpdateAiSettingRequest request);
        Task DeleteAsync(Guid id);
    }
}
