using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Plan;

namespace Application.Services
{
    public interface IPlanService
    {
        Task<PagedResult<PlanResponse>> GetPagedAsync(PaginationRequest request);
        Task<List<PlanResponse>> GetActivePlansAsync();
        Task<PlanResponse> GetByIdAsync(Guid id);
        Task<PlanResponse> CreateAsync(CreatePlanRequest request);
        Task UpdateAsync(Guid id, UpdatePlanRequest request);
        Task DeleteAsync(Guid id);
    }
}
