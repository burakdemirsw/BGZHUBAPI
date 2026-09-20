using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Prompt;

namespace Application.Services
{
    public interface IPromptService
    {
        Task<PagedResult<PromptResponse>> GetPagedAsync(PaginationRequest request);
        Task<PromptResponse> GetByIdAsync(Guid id);
        Task<PromptResponse> CreateAsync(CreatePromptRequest request);
        Task UpdateAsync(Guid id, UpdatePromptRequest request);
        Task DeleteAsync(Guid id);
    }
}
