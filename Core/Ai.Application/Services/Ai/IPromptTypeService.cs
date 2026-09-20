using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.PromptType;

namespace Ai.Application.Services
{
    public interface IPromptTypeService
    {
        Task<PagedResult<PromptTypeResponse>> GetPagedAsync(PaginationRequest request);
        Task<PromptTypeResponse> GetByIdAsync(Guid id);
        Task<PromptTypeResponse> CreateAsync(CreatePromptTypeRequest request);
        Task UpdateAsync(Guid id, UpdatePromptTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
