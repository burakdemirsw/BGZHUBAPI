using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Tag;

namespace Application.Services
{
    public interface ITagService
    {
        Task<List<TagResponse>> GetAllAsync();
        Task<TagResponse> GetByIdAsync(Guid id);
        Task<List<TagResponse>> GetByUserIdAsync(Guid userId);
        Task<TagResponse> CreateAsync(CreateTagRequest request);
        Task UpdateAsync(Guid id, UpdateTagRequest request);
        Task DeleteAsync(Guid id);
    }
}
