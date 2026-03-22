using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.UserIntegrationUserSocialMediaAccount;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserIntegrationUserSocialMediaAccountService : IUserIntegrationUserSocialMediaAccountService
    {
        private readonly IUserIntegrationUserSocialMediaAccountRepository _repository;
        private readonly ICompanyRepository _companyRepository;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IUserSocialMediaAccountRepository _userSocialMediaAccountRepository;
        private readonly IUserRepository _userRepository;

        public UserIntegrationUserSocialMediaAccountService(
            IUserIntegrationUserSocialMediaAccountRepository repository,
            ICompanyRepository companyRepository,
            IIntegrationUserRepository integrationUserRepository,
            IUserSocialMediaAccountRepository userSocialMediaAccountRepository,
            IUserRepository userRepository)
        {
            _repository = repository;
            _companyRepository = companyRepository;
            _integrationUserRepository = integrationUserRepository;
            _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
            _userRepository = userRepository;
        }

        public async Task<PagedResult<UserIntegrationUserSocialMediaAccountResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository
                .GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(x => x.CreatedDate)
                    : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<UserIntegrationUserSocialMediaAccountResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<UserIntegrationUserSocialMediaAccountResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.UserIntegrationUserSocialMediaAccountNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId)
        {
            var items = await _repository
                .GetWhere(x => x.IntegrationUserId == integrationUserId, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserSocialMediaAccountIdAsync(Guid userSocialMediaAccountId)
        {
            var items = await _repository
                .GetWhere(x => x.UserSocialMediaAccountId == userSocialMediaAccountId, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _repository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<PagedResult<UserIntegrationUserSocialMediaAccountResponse>> GetByCompanyIdAsync(Guid companyId, PaginationRequest request)
        {
            var query = _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(x => x.Company)
                .Include(x => x.User)
                .Include(x => x.IntegrationUser)
                    .ThenInclude(iu => iu.Integration)
                .Include(x => x.UserSocialMediaAccount)
                    .ThenInclude(usma => usma.SocialMediaAccount)
                .OrderByDescending(x => x.CreatedDate)
                .AsQueryable();

            var totalCount = await query.CountAsync();

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<UserIntegrationUserSocialMediaAccountResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<UserIntegrationUserSocialMediaAccountResponse> CreateAsync(CreateUserIntegrationUserSocialMediaAccountRequest request)
        {
            await ValidateForeignKeysAsync(request.CompanyId, request.IntegrationUserId, request.UserSocialMediaAccountId, request.UserId);

            var entity = new UserIntegrationUserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                IntegrationUserId = request.IntegrationUserId,
                UserSocialMediaAccountId = request.UserSocialMediaAccountId,
                UserId = request.UserId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateUserIntegrationUserSocialMediaAccountRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserIntegrationUserSocialMediaAccountNotFound;

            await ValidateForeignKeysAsync(request.CompanyId, request.IntegrationUserId, request.UserSocialMediaAccountId, request.UserId);

            entity.CompanyId = request.CompanyId;
            entity.IntegrationUserId = request.IntegrationUserId;
            entity.UserSocialMediaAccountId = request.UserSocialMediaAccountId;
            entity.UserId = request.UserId;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserIntegrationUserSocialMediaAccountNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private async Task ValidateForeignKeysAsync(Guid companyId, Guid integrationUserId, Guid userSocialMediaAccountId, Guid userId)
        {
            if (await _companyRepository.GetByIdAsync(companyId) is null)
                throw AppErrors.CompanyNotFound;

            if (await _integrationUserRepository.GetByIdAsync(integrationUserId) is null)
                throw AppErrors.ApplicationUserNotFound;

            if (await _userSocialMediaAccountRepository.GetByIdAsync(userSocialMediaAccountId) is null)
                throw AppErrors.SocialMediaAccountNotFound;

            if (await _userRepository.GetByIdAsync(userId) is null)
                throw AppErrors.UserNotFound;
        }

        private static UserIntegrationUserSocialMediaAccountResponse MapToResponse(UserIntegrationUserSocialMediaAccount x)
        {
            return new UserIntegrationUserSocialMediaAccountResponse(
                x.Id,
                x.CompanyId,
                x.Company?.Name,
                x.IntegrationUserId,
                x.IntegrationUser?.Integration?.IntegrationDescription,
                x.UserSocialMediaAccountId,
                x.UserSocialMediaAccount?.SocialMediaAccount?.Name,
                x.UserId,
                x.User?.Name,
                x.User?.LastName,
                x.CreatedDate,
                x.UpdatedDate);
        }
    }
}
