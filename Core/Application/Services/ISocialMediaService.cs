using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.SocialMedia;

namespace Application.Services
{
    /// <summary>
    /// SocialMediaAccount, Description ve Property işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface ISocialMediaService
    {
        // SocialMediaAccount
        Task<List<SocialMediaAccountResponse>> GetAllAccountsAsync();
        Task<SocialMediaAccountResponse> GetAccountByIdAsync(Guid id);
        Task<List<SocialMediaAccountResponse>> GetAccountsByUserIdAsync(Guid userId);
        Task<SocialMediaAccountResponse> CreateAccountAsync(CreateSocialMediaAccountRequest request);
        Task UpdateAccountAsync(Guid id, UpdateSocialMediaAccountRequest request);
        Task DeleteAccountAsync(Guid id);

        // SocialMediaAccountDescription
        Task<List<SocialMediaAccountDescriptionResponse>> GetAllDescriptionsAsync();
        Task<SocialMediaAccountDescriptionResponse> GetDescriptionByIdAsync(Guid id);
        Task<List<SocialMediaAccountDescriptionResponse>> GetDescriptionsByAccountIdAsync(Guid accountId);
        Task<SocialMediaAccountDescriptionResponse> CreateDescriptionAsync(CreateSocialMediaAccountDescriptionRequest request);
        Task UpdateDescriptionAsync(Guid id, UpdateSocialMediaAccountDescriptionRequest request);
        Task DeleteDescriptionAsync(Guid id);

        // SocialMediaAccountProperty
        Task<List<SocialMediaAccountPropertyResponse>> GetAllPropertiesAsync();
        Task<SocialMediaAccountPropertyResponse> GetPropertyByIdAsync(Guid id);
        Task<List<SocialMediaAccountPropertyResponse>> GetPropertiesByAccountIdAsync(Guid accountId);
        Task<SocialMediaAccountPropertyResponse> CreatePropertyAsync(CreateSocialMediaAccountPropertyRequest request);
        Task UpdatePropertyAsync(Guid id, UpdateSocialMediaAccountPropertyRequest request);
        Task DeletePropertyAsync(Guid id);

        // UserSocialMediaAccount
        Task<List<UserSocialMediaAccountResponse>> GetAllUserAccountsAsync();
        Task<UserSocialMediaAccountResponse> GetUserAccountByIdAsync(Guid id);
        Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByUserIdAsync(Guid userId);
        Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByAccountIdAsync(Guid accountId);
        Task<UserSocialMediaAccountResponse> CreateUserAccountAsync(CreateUserSocialMediaAccountRequest request);
        Task UpdateUserAccountAsync(Guid id, UpdateUserSocialMediaAccountRequest request);
        Task DeleteUserAccountAsync(Guid id);
    }
}
