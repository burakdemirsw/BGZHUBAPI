using System;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionUsage;

namespace Application.Services
{
    public interface ISubscriptionUsageService
    {
        Task<PagedResult<SubscriptionUsageResponse>> GetPagedAsync(PaginationRequest request);
        Task<SubscriptionUsageResponse> GetByIdAsync(Guid id);
        Task<SubscriptionUsageResponse?> GetCurrentByCompanyIdAsync(Guid companyId);
        Task<SubscriptionUsageResponse> CreateAsync(CreateSubscriptionUsageRequest request);
        Task UpdateAsync(Guid id, UpdateSubscriptionUsageRequest request);
        Task DeleteAsync(Guid id);
    }
}
