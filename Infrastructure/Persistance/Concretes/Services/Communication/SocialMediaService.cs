using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
using Application.DTOs.SocialMedia;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class SocialMediaService : ISocialMediaService
    {
        private readonly ISocialMediaAccountRepository _accountRepository;
        private readonly IUserSocialMediaAccountPropertyRepository _propertyRepository;
        private readonly IUserSocialMediaAccountRepository _userAccountRepository;
        private readonly IUserIntegrationUserSocialMediaAccountRepository _integrationUserSmRepository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IUserRepository _userRepository;
        private readonly IMailSettingService _mailSettingService;
        private readonly IConfiguration _configuration;

        public SocialMediaService(
            ISocialMediaAccountRepository accountRepository,
            IUserSocialMediaAccountPropertyRepository propertyRepository,
            IUserSocialMediaAccountRepository userAccountRepository,
            IUserIntegrationUserSocialMediaAccountRepository integrationUserSmRepository,
            ICompanyRepository companyRepository,
            IUserRepository userRepository,
            IMailSettingService mailSettingService,
            IConfiguration configuration)
        {
            _accountRepository = accountRepository;
            _propertyRepository = propertyRepository;
            _userAccountRepository = userAccountRepository;
            _integrationUserSmRepository = integrationUserSmRepository;
            _companyRepository = companyRepository;
            _userRepository = userRepository;
            _mailSettingService = mailSettingService;
            _configuration = configuration;
        }

        // ══════════════════════════════════════
        //  SOCIAL MEDIA ACCOUNT
        // ══════════════════════════════════════

        public async Task<PagedResult<SocialMediaAccountResponse>> GetAccountsPagedAsync(PaginationRequest request)
        {
            var query = _accountRepository.GetWhere(
                a => a.UserSocialMediaAccounts.Any(u => u.CompanyId == request.CompanyId),
                tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(a => a.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending
                    ? query.OrderByDescending(a => a.Name)
                    : query.OrderBy(a => a.Name),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(a => a.CreatedDate)
                    : query.OrderBy(a => a.CreatedDate),
                _ => query.OrderBy(a => a.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(a => MapToAccountResponse(a))
                .ToListAsync();

            return PagedResult<SocialMediaAccountResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<SocialMediaAccountResponse> GetAccountByIdAsync(Guid id)
        {
            var account = await _accountRepository.GetByIdAsync(id);
            if (account is null)
                throw AppErrors.SocialMediaAccountNotFound;

            return MapToAccountResponse(account);
        }

        public async Task<List<SocialMediaAccountResponse>> GetAccountsByUserIdAsync(Guid userId)
        {
            // UserSocialMediaAccount üzerinden yapılmalı
            throw new NotImplementedException("Use GetUserAccountsByUserIdAsync instead");
        }

        public async Task<SocialMediaAccountResponse> CreateAccountAsync(CreateSocialMediaAccountRequest request)
        {
            var account = new SocialMediaAccount
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                PhotoUrl = request.PhotoUrl ?? string.Empty,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _accountRepository.AddAsync(account);
            await _accountRepository.SaveChangesAsync();

            return MapToAccountResponse(account);
        }

        public async Task UpdateAccountAsync(Guid id, UpdateSocialMediaAccountRequest request)
        {
            var account = await _accountRepository.GetByIdAsync(id);
            if (account is null)
                throw AppErrors.SocialMediaAccountNotFound;

            account.Name = request.Name;
            account.PhotoUrl = request.PhotoUrl ?? string.Empty;
            account.IsBlocked = request.IsBlocked;
            account.UpdatedDate = DateTime.Now;

            _accountRepository.Update(account);
            await _accountRepository.SaveChangesAsync();
        }

        public async Task DeleteAccountAsync(Guid id)
        {
            var account = await _accountRepository.GetByIdAsync(id);
            if (account is null)
                throw AppErrors.SocialMediaAccountNotFound;

            _accountRepository.Remove(account);
            await _accountRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  SOCIAL MEDIA ACCOUNT PROPERTY (UserSocialMediaAccountProperty)
        // ══════════════════════════════════════

        public async Task<PagedResult<SocialMediaAccountPropertyResponse>> GetPropertiesPagedAsync(PaginationRequest request)
        {
            var query = _propertyRepository.GetWhere(
                p => p.UserSocialMediaAccount.UserIntegrationUserSocialMediaAccounts
                    .Any(u => u.CompanyId == request.CompanyId), tracking: false)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(p => 
                    p.Key.ToLower().Contains(searchTerm) || 
                    p.Value.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "key" => request.SortDescending
                    ? query.OrderByDescending(p => p.Key)
                    : query.OrderBy(p => p.Key),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(p => p.CreatedDate)
                    : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderBy(p => p.Key)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(p => MapToPropertyResponse(p))
                .ToListAsync();

            return PagedResult<SocialMediaAccountPropertyResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<SocialMediaAccountPropertyResponse> GetPropertyByIdAsync(Guid id)
        {
            var property = await _propertyRepository.GetByIdAsync(id);
            if (property is null)
                throw AppErrors.SocialMediaPropertyNotFound;

            return MapToPropertyResponse(property);
        }

        public async Task<List<SocialMediaAccountPropertyResponse>> GetPropertiesByAccountIdAsync(Guid accountId)
        {
            var items = await _propertyRepository
                .GetWhere(p => p.UserSocialMediaAccountId == accountId, tracking: false)
                .ToListAsync();
            return items.Select(p => MapToPropertyResponse(p)).ToList();
        }

        public async Task<SocialMediaAccountPropertyResponse> CreatePropertyAsync(CreateSocialMediaAccountPropertyRequest request)
        {
            var property = new UserSocialMediaAccountProperty
            {
                Id = Guid.NewGuid(),
                UserSocialMediaAccountId = request.UserSocialMediaAccountId,
                Key = request.Key,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _propertyRepository.AddAsync(property);
            await _propertyRepository.SaveChangesAsync();

            return MapToPropertyResponse(property);
        }

        public async Task UpdatePropertyAsync(Guid id, UpdateSocialMediaAccountPropertyRequest request)
        {
            var property = await _propertyRepository.GetByIdAsync(id);
            if (property is null)
                throw AppErrors.SocialMediaPropertyNotFound;

            property.UserSocialMediaAccountId = request.UserSocialMediaAccountId;
            property.Key = request.Key;
            property.Value = request.Value;
            property.IsBlocked = request.IsBlocked;
            property.UpdatedDate = DateTime.Now;

            _propertyRepository.Update(property);
            await _propertyRepository.SaveChangesAsync();
        }

        public async Task DeletePropertyAsync(Guid id)
        {
            var property = await _propertyRepository.GetByIdAsync(id);
            if (property is null)
                throw AppErrors.SocialMediaPropertyNotFound;

            _propertyRepository.Remove(property);
            await _propertyRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  VALIDATION
        // ══════════════════════════════════════

        private async Task ValidateUserAccountForeignKeysAsync(Guid companyId, Guid userId, Guid socialMediaAccountId)
        {
            var company = await _companyRepository.GetByIdAsync(companyId);
            if (company is null)
                throw AppErrors.CompanyNotFound;

            var user = await _userRepository.GetByIdAsync(userId);
            if (user is null)
                throw AppErrors.UserNotFound;

            var account = await _accountRepository.GetByIdAsync(socialMediaAccountId);
            if (account is null)
                throw AppErrors.SocialMediaAccountNotFound;
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static SocialMediaAccountResponse MapToAccountResponse(SocialMediaAccount a)
        {
            return new SocialMediaAccountResponse(a.Id, a.Name, a.PhotoUrl, a.IsBlocked, a.CreatedDate, a.UpdatedDate);
        }

        private static SocialMediaAccountPropertyResponse MapToPropertyResponse(UserSocialMediaAccountProperty p)
        {
            return new SocialMediaAccountPropertyResponse(p.Id, p.UserSocialMediaAccountId, p.Key,
                p.Value, p.IsBlocked, p.CreatedDate, p.UpdatedDate);
        }
        private static UserSocialMediaAccountResponse MapToUserAccountResponse(UserSocialMediaAccount u)
        {
            return new UserSocialMediaAccountResponse(u.Id, u.CompanyId, u.UserId, u.SocialMediaAccountId,
                u.SocialMediaAccount?.Name, u.SocialMediaAccount?.PhotoUrl,
                u.IsBlocked, u.CreatedDate, u.UpdatedDate);
        }

        // ======================================
        //  USER SOCIAL MEDIA ACCOUNT
        // ======================================

        public async Task<PagedResult<UserSocialMediaAccountResponse>> GetUserAccountsPagedAsync(PaginationRequest request)
        {
            var query = _userAccountRepository.GetWhere(
                u => u.CompanyId == request.CompanyId, tracking: false)
                .Include(u => u.SocialMediaAccount)
                .AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(u => u.CreatedDate)
                    : query.OrderBy(u => u.CreatedDate),
                _ => query.OrderByDescending(u => u.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(u => MapToUserAccountResponse(u))
                .ToListAsync();

            return PagedResult<UserSocialMediaAccountResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<UserSocialMediaAccountResponse> GetUserAccountByIdAsync(Guid id)
        {
            var userAccount = await _userAccountRepository.GetByIdAsync(id);
            if (userAccount is null)
                throw AppErrors.SocialMediaAccountNotFound;

            return MapToUserAccountResponse(userAccount);
        }

        public async Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByUserIdAsync(Guid userId)
        {
            var items = await _userAccountRepository
                .GetWhere(u => u.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(u => MapToUserAccountResponse(u)).ToList();
        }

        public async Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByAccountIdAsync(Guid accountId)
        {
            var items = await _userAccountRepository
                .GetWhere(u => u.SocialMediaAccountId == accountId, tracking: false)
                .ToListAsync();
            return items.Select(u => MapToUserAccountResponse(u)).ToList();
        }

        public async Task<UserSocialMediaAccountResponse> CreateUserAccountAsync(CreateUserSocialMediaAccountRequest request)
        {
            await ValidateUserAccountForeignKeysAsync(request.CompanyId, request.UserId, request.SocialMediaAccountId);

            var userAccount = new UserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userAccountRepository.AddAsync(userAccount);
            await _userAccountRepository.SaveChangesAsync();

            await SendSocialMediaConnectedMailAsync(request.UserId, request.SocialMediaAccountId);

            return MapToUserAccountResponse(userAccount);
        }

        public async Task UpdateUserAccountAsync(Guid id, UpdateUserSocialMediaAccountRequest request)
        {
            var userAccount = await _userAccountRepository.GetByIdAsync(id);
            if (userAccount is null)
                throw AppErrors.SocialMediaAccountNotFound;

            await ValidateUserAccountForeignKeysAsync(request.CompanyId, request.UserId, request.SocialMediaAccountId);

            userAccount.CompanyId = request.CompanyId;
            userAccount.UserId = request.UserId;
            userAccount.SocialMediaAccountId = request.SocialMediaAccountId;
            userAccount.IsBlocked = request.IsBlocked;
            userAccount.UpdatedDate = DateTime.Now;

            _userAccountRepository.Update(userAccount);
            await _userAccountRepository.SaveChangesAsync();
        }

        public async Task DeleteUserAccountAsync(Guid id)
        {
            var userAccount = await _userAccountRepository.GetByIdAsync(id);
            if (userAccount is null)
                throw AppErrors.SocialMediaAccountNotFound;

            _userAccountRepository.Remove(userAccount);
            await _userAccountRepository.SaveChangesAsync();
        }

        public async Task DeleteUserAccountWithRelationsAsync(DeleteUserSocialMediaAccountWithRelationsRequest request)
        {
            var userAccount = await _userAccountRepository
                .GetWhere(u => u.Id == request.Id && u.CompanyId == request.CompanyId)
                .Include(u => u.UserSocialMediaAccountProperties)
                .Include(u => u.UserIntegrationUserSocialMediaAccounts)
                .FirstOrDefaultAsync();

            if (userAccount is null)
                throw AppErrors.SocialMediaAccountNotFound;

            if (userAccount.UserIntegrationUserSocialMediaAccounts?.Count > 0)
                _integrationUserSmRepository.RemoveRange(userAccount.UserIntegrationUserSocialMediaAccounts);

            if (userAccount.UserSocialMediaAccountProperties?.Count > 0)
                _propertyRepository.RemoveRange(userAccount.UserSocialMediaAccountProperties);

            _userAccountRepository.Remove(userAccount);
            await _userAccountRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  COMPANY BAZLI SORGULAR
        // ══════════════════════════════════════

        public async Task<List<SocialMediaAccountResponse>> GetAccountsByCompanyIdAsync(Guid companyId)
        {
            var items = await _accountRepository
                .GetWhere(a => a.UserSocialMediaAccounts.Any(u => u.CompanyId == companyId), tracking: false)
                .ToListAsync();

            return items.Select(MapToAccountResponse).ToList();
        }

        public async Task<List<UserSocialMediaAccountResponse>> GetUserAccountsByCompanyIdAsync(Guid companyId)
        {
            var items = await _userAccountRepository
                .GetWhere(u => u.CompanyId == companyId, tracking: false)
                .Include(u => u.SocialMediaAccount)
                .ToListAsync();

            return items.Select(MapToUserAccountResponse).ToList();
        }

        public async Task<List<SocialMediaAccountPropertyResponse>> GetPropertiesByCompanyIdAsync(Guid companyId)
        {
            var items = await _propertyRepository
                .GetWhere(p => p.UserSocialMediaAccount.CompanyId == companyId, tracking: false)
                .ToListAsync();

            return items.Select(MapToPropertyResponse).ToList();
        }

        // ══════════════════════════════════════
        //  EMAIL NOTIFICATION
        // ══════════════════════════════════════

        private async Task SendSocialMediaConnectedMailAsync(Guid userId, Guid socialMediaAccountId)
        {
            try
            {
                var allSettings = await _mailSettingService.GetAllAsync();
                var defaultSetting = allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
                if (defaultSetting is null)
                    return;

                var user = await _userRepository.GetByIdAsync(userId);
                if (user is null)
                    return;

                var account = await _accountRepository.GetByIdAsync(socialMediaAccountId);
                if (account is null)
                    return;

                var detailUrl = _configuration["App:SocialMediaUrl"] ?? "#";

                await _mailSettingService.SendSocialMediaConnectedMailAsync(new SendSocialMediaConnectedMailRequest(
                    MailSettingId: defaultSetting.Id,
                    To: user.Email,
                    UserName: $"{user.Name} {user.LastName}",
                    Platform: account.Name,
                    AccountName: account.Name,
                    ConnectedDate: DateTime.Now.ToString("dd.MM.yyyy"),
                    DetailUrl: detailUrl));
            }
            catch
            {
                // Mail gönderimi başarısız olsa bile ana işlem engellenmez
            }
        }
    }
}