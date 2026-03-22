using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.UserIntegrationUserSocialMediaAccount;

namespace Application.Services
{
    public interface IUserIntegrationUserSocialMediaAccountService
    {
        Task<PagedResult<UserIntegrationUserSocialMediaAccountResponse>> GetPagedAsync(PaginationRequest request);
        Task<UserIntegrationUserSocialMediaAccountResponse> GetByIdAsync(Guid id);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserSocialMediaAccountIdAsync(Guid userSocialMediaAccountId);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId);
        Task<PagedResult<UserIntegrationUserSocialMediaAccountResponse>> GetByCompanyIdAsync(Guid companyId, PaginationRequest request);
        Task<UserIntegrationUserSocialMediaAccountResponse> CreateAsync(CreateUserIntegrationUserSocialMediaAccountRequest request);
        Task UpdateAsync(Guid id, UpdateUserIntegrationUserSocialMediaAccountRequest request);
        Task DeleteAsync(Guid id);
    }
}
