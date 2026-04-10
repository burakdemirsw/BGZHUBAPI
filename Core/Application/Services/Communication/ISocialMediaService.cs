using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.SocialMedia;

namespace Application.Services
{
    public interface ISocialMediaService
    {
        // SocialMediaAccount
        Task<PagedResult<SocialMediaAccountResponse>> GetAccountsPagedAsync(PaginationRequest request);
        Task<SocialMediaAccountResponse> GetAccountByIdAsync(Guid id);
        Task<List<SocialMediaAccountResponse>> GetAccountsByUserIdAsync(Guid userId);
        Task<SocialMediaAccountResponse> CreateAccountAsync(CreateSocialMediaAccountRequest request);
        Task UpdateAccountAsync(Guid id, UpdateSocialMediaAccountRequest request);
        Task DeleteAccountAsync(Guid id);

        // UserSocialMediaAccountProperty
        Task<PagedResult<SocialMediaAccountPropertyResponse>> GetPropertiesPagedAsync(PaginationRequest request);
        Task<SocialMediaAccountPropertyResponse> GetPropertyByIdAsync(Guid id);
        Task<List<SocialMediaAccountPropertyResponse>> GetPropertiesByAccountIdAsync(Guid accountId);
        Task<SocialMediaAccountPropertyResponse> CreatePropertyAsync(CreateSocialMediaAccountPropertyRequest request);
        Task UpdatePropertyAsync(Guid id, UpdateSocialMediaAccountPropertyRequest request);
        Task DeletePropertyAsync(Guid id);

        // UserSocialMediaAccount
        Task<PagedResult<UserSocialMediaAccountResponse>> GetUserAccountsPagedAsync(PaginationRequest request);
        Task<UserSocialMediaAccountResponse> GetUserAccountByIdAsync(Guid id);
        Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByUserIdAsync(Guid userId);
        Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByAccountIdAsync(Guid accountId);
        Task<UserSocialMediaAccountResponse> CreateUserAccountAsync(CreateUserSocialMediaAccountRequest request);
        Task UpdateUserAccountAsync(Guid id, UpdateUserSocialMediaAccountRequest request);
        Task DeleteUserAccountAsync(Guid id);

        /// <summary>
        /// UserSocialMediaAccount ve ilişkili Properties ile IntegrationUserSocialMediaAccounts kayıtlarını toplu siler.
        /// </summary>
        Task DeleteUserAccountWithRelationsAsync(DeleteUserSocialMediaAccountWithRelationsRequest request);

        // Company bazlı sorgular
        Task<List<SocialMediaAccountResponse>> GetAccountsByCompanyIdAsync(Guid companyId);
        Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByCompanyIdAsync(Guid companyId);
        Task<List<SocialMediaAccountPropertyResponse>> GetPropertiesByCompanyIdAsync(Guid companyId);
    }
}
