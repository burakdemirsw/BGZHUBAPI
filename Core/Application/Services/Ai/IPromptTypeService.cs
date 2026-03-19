using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.PromptType;

namespace Application.Services
{
    public interface IPromptTypeService
    {
        Task<List<PromptTypeResponse>> GetAllAsync();
        Task<PromptTypeResponse> GetByIdAsync(Guid id);
        Task<PromptTypeResponse> CreateAsync(CreatePromptTypeRequest request);
        Task UpdateAsync(Guid id, UpdatePromptTypeRequest request);
        Task DeleteAsync(Guid id);
    }
}
