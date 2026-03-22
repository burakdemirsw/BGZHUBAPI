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
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIntegrationUserIdAsync(Guid userIntegrationUserId);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserSocialMediaAccountIdAsync(Guid userSocialMediaAccountId);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId);
        Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<UserIntegrationUserSocialMediaAccountResponse> CreateAsync(CreateUserIntegrationUserSocialMediaAccountRequest request);
        Task UpdateAsync(Guid id, UpdateUserIntegrationUserSocialMediaAccountRequest request);
        Task DeleteAsync(Guid id);
    }
}
