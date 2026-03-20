using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationSocialMediaAccount;

namespace Application.Services
{
    public interface IIntegrationSocialMediaAccountService
    {
        Task<PagedResult<IntegrationSocialMediaAccountResponse>> GetPagedAsync(PaginationRequest request);
        Task<IntegrationSocialMediaAccountResponse> GetByIdAsync(Guid id);
        Task<List<IntegrationSocialMediaAccountResponse>> GetByIntegrationIdAsync(Guid integrationId);
        Task<List<IntegrationSocialMediaAccountResponse>> GetBySocialMediaAccountIdAsync(Guid socialMediaAccountId);
        Task<List<IntegrationSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId);
        Task<IntegrationSocialMediaAccountResponse> CreateAsync(CreateIntegrationSocialMediaAccountRequest request);
        Task UpdateAsync(Guid id, UpdateIntegrationSocialMediaAccountRequest request);
        Task DeleteAsync(Guid id);
    }
}
