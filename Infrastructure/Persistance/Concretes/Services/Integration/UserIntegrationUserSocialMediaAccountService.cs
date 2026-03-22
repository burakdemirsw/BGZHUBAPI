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

        public UserIntegrationUserSocialMediaAccountService(IUserIntegrationUserSocialMediaAccountRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<UserIntegrationUserSocialMediaAccountResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (request.CompanyId.HasValue)
                query = query.Where(x => x.CompanyId == request.CompanyId.Value);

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
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.UserIntegrationUserSocialMediaAccountNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIntegrationUserIdAsync(Guid userIntegrationUserId)
        {
            var items = await _repository
                .GetWhere(x => x.UserIntegrationUserId == userIntegrationUserId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserSocialMediaAccountIdAsync(Guid userSocialMediaAccountId)
        {
            var items = await _repository
                .GetWhere(x => x.UserSocialMediaAccountId == userSocialMediaAccountId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _repository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<UserIntegrationUserSocialMediaAccountResponse>> GetByCompanyIdAsync(Guid companyId)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<UserIntegrationUserSocialMediaAccountResponse> CreateAsync(CreateUserIntegrationUserSocialMediaAccountRequest request)
        {
            var entity = new UserIntegrationUserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                UserIntegrationUserId = request.UserIntegrationUserId,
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

            entity.CompanyId = request.CompanyId;
            entity.UserIntegrationUserId = request.UserIntegrationUserId;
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

        private static UserIntegrationUserSocialMediaAccountResponse MapToResponse(UserIntegrationUserSocialMediaAccount x)
        {
            return new UserIntegrationUserSocialMediaAccountResponse(
                x.Id, x.CompanyId, x.UserIntegrationUserId, x.UserSocialMediaAccountId, x.UserId,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
