using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.Tag;

namespace Ai.Application.Services
{
    public interface ITagService
    {
        Task<PagedResult<TagResponse>> GetPagedAsync(PaginationRequest request);
        Task<TagResponse> GetByIdAsync(Guid id);
        Task<List<TagResponse>> GetByUserIdAsync(Guid userId);
        Task<List<TagResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<TagResponse> CreateAsync(CreateTagRequest request);
        Task UpdateAsync(Guid id, UpdateTagRequest request);
        Task DeleteAsync(Guid id);
    }
}
