using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.SocialMedia;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class SocialMediaService : ISocialMediaService
    {
        private readonly ISocialMediaAccountRepository _accountRepository;
        private readonly ISocialMediaAccountDescriptionRepository _descriptionRepository;
        private readonly IUserSocialMediaAccountPropertyRepository _propertyRepository;
        private readonly IUserSocialMediaAccountRepository _userAccountRepository;

        public SocialMediaService(
            ISocialMediaAccountRepository accountRepository,
            ISocialMediaAccountDescriptionRepository descriptionRepository,
            IUserSocialMediaAccountPropertyRepository propertyRepository,
            IUserSocialMediaAccountRepository userAccountRepository)
        {
            _accountRepository = accountRepository;
            _descriptionRepository = descriptionRepository;
            _propertyRepository = propertyRepository;
            _userAccountRepository = userAccountRepository;
        }

        // ══════════════════════════════════════
        //  SOCIAL MEDIA ACCOUNT
        // ══════════════════════════════════════

        public async Task<List<SocialMediaAccountResponse>> GetAllAccountsAsync()
        {
            var items = await _accountRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToAccountResponse(a)).ToList();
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
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            account.IsBlocked = request.IsBlocked;
            account.UpdatedDate = DateTime.UtcNow;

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
        //  SOCIAL MEDIA ACCOUNT DESCRIPTION
        // ══════════════════════════════════════

        public async Task<List<SocialMediaAccountDescriptionResponse>> GetAllDescriptionsAsync()
        {
            var items = await _descriptionRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(d => MapToDescriptionResponse(d)).ToList();
        }

        public async Task<SocialMediaAccountDescriptionResponse> GetDescriptionByIdAsync(Guid id)
        {
            var description = await _descriptionRepository.GetByIdAsync(id);
            if (description is null)
                throw AppErrors.SocialMediaDescriptionNotFound;

            return MapToDescriptionResponse(description);
        }

        public async Task<List<SocialMediaAccountDescriptionResponse>> GetDescriptionsByAccountIdAsync(Guid accountId)
        {
            var items = await _descriptionRepository
                .GetWhere(d => d.SocialMediaAccountId == accountId, tracking: false)
                .ToListAsync();
            return items.Select(d => MapToDescriptionResponse(d)).ToList();
        }

        public async Task<SocialMediaAccountDescriptionResponse> CreateDescriptionAsync(CreateSocialMediaAccountDescriptionRequest request)
        {
            var description = new SocialMediaAccountDescription
            {
                Id = Guid.NewGuid(),
                SocialMediaAccountId = request.SocialMediaAccountId,
                LangCode = request.LangCode,
                Description = request.Description,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _descriptionRepository.AddAsync(description);
            await _descriptionRepository.SaveChangesAsync();

            return MapToDescriptionResponse(description);
        }

        public async Task UpdateDescriptionAsync(Guid id, UpdateSocialMediaAccountDescriptionRequest request)
        {
            var description = await _descriptionRepository.GetByIdAsync(id);
            if (description is null)
                throw AppErrors.SocialMediaDescriptionNotFound;

            description.SocialMediaAccountId = request.SocialMediaAccountId;
            description.LangCode = request.LangCode;
            description.Description = request.Description;
            description.IsBlocked = request.IsBlocked;
            description.UpdatedDate = DateTime.UtcNow;

            _descriptionRepository.Update(description);
            await _descriptionRepository.SaveChangesAsync();
        }

        public async Task DeleteDescriptionAsync(Guid id)
        {
            var description = await _descriptionRepository.GetByIdAsync(id);
            if (description is null)
                throw AppErrors.SocialMediaDescriptionNotFound;

            _descriptionRepository.Remove(description);
            await _descriptionRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  SOCIAL MEDIA ACCOUNT PROPERTY
        // ══════════════════════════════════════

        public async Task<List<SocialMediaAccountPropertyResponse>> GetAllPropertiesAsync()
        {
            var items = await _propertyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(p => MapToPropertyResponse(p)).ToList();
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
                .GetWhere(p => p.SocialMediaAccountId == accountId, tracking: false)
                .ToListAsync();
            return items.Select(p => MapToPropertyResponse(p)).ToList();
        }

        public async Task<SocialMediaAccountPropertyResponse> CreatePropertyAsync(CreateSocialMediaAccountPropertyRequest request)
        {
            var property = new UserSocialMediaAccountProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                Key = request.Key,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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

            property.UserId = request.UserId;
            property.SocialMediaAccountId = request.SocialMediaAccountId;
            property.Key = request.Key;
            property.Value = request.Value;
            property.IsBlocked = request.IsBlocked;
            property.UpdatedDate = DateTime.UtcNow;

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
        //  MAPPING
        // ══════════════════════════════════════

        private static SocialMediaAccountResponse MapToAccountResponse(SocialMediaAccount a)
        {
            return new SocialMediaAccountResponse(a.Id, a.Name, a.IsBlocked, a.CreatedDate, a.UpdatedDate);
        }

        private static SocialMediaAccountDescriptionResponse MapToDescriptionResponse(SocialMediaAccountDescription d)
        {
            return new SocialMediaAccountDescriptionResponse(d.Id, d.SocialMediaAccountId, d.LangCode,
                d.Description, d.IsBlocked, d.CreatedDate, d.UpdatedDate);
        }

        private static SocialMediaAccountPropertyResponse MapToPropertyResponse(UserSocialMediaAccountProperty p)
        {
            return new SocialMediaAccountPropertyResponse(p.Id, p.UserId, p.SocialMediaAccountId, p.Key,
                p.Value, p.IsBlocked, p.CreatedDate, p.UpdatedDate);
        }
        private static UserSocialMediaAccountResponse MapToUserAccountResponse(UserSocialMediaAccount u)
        {
            return new UserSocialMediaAccountResponse(u.Id, u.UserId, u.SocialMediaAccountId,
                u.IsBlocked, u.CreatedDate, u.UpdatedDate);
        }

        // ======================================
        //  USER SOCIAL MEDIA ACCOUNT
        // ======================================

        public async Task<List<UserSocialMediaAccountResponse>> GetAllUserAccountsAsync()
        {
            var items = await _userAccountRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(u => MapToUserAccountResponse(u)).ToList();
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
            var userAccount = new UserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _userAccountRepository.AddAsync(userAccount);
            await _userAccountRepository.SaveChangesAsync();

            return MapToUserAccountResponse(userAccount);
        }

        public async Task UpdateUserAccountAsync(Guid id, UpdateUserSocialMediaAccountRequest request)
        {
            var userAccount = await _userAccountRepository.GetByIdAsync(id);
            if (userAccount is null)
                throw AppErrors.SocialMediaAccountNotFound;

            userAccount.UserId = request.UserId;
            userAccount.SocialMediaAccountId = request.SocialMediaAccountId;
            userAccount.IsBlocked = request.IsBlocked;
            userAccount.UpdatedDate = DateTime.UtcNow;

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
    }
}