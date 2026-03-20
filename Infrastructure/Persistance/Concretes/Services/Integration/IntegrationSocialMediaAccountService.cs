using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.IntegrationSocialMediaAccount;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationSocialMediaAccountService : IIntegrationSocialMediaAccountService
    {
        private readonly IIntegrationSocialMediaAccountRepository _repository;

        public IntegrationSocialMediaAccountService(IIntegrationSocialMediaAccountRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<IntegrationSocialMediaAccountResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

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

            return PagedResult<IntegrationSocialMediaAccountResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationSocialMediaAccountResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationSocialMediaAccountNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<IntegrationSocialMediaAccountResponse>> GetByIntegrationIdAsync(Guid integrationId)
        {
            var items = await _repository
                .GetWhere(x => x.IntegrationId == integrationId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<IntegrationSocialMediaAccountResponse>> GetBySocialMediaAccountIdAsync(Guid socialMediaAccountId)
        {
            var items = await _repository
                .GetWhere(x => x.SocialMediaAccountId == socialMediaAccountId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<IntegrationSocialMediaAccountResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _repository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<IntegrationSocialMediaAccountResponse> CreateAsync(CreateIntegrationSocialMediaAccountRequest request)
        {
            var entity = new IntegrationSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                SocialMediaAccountId = request.SocialMediaAccountId,
                UserId = request.UserId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateIntegrationSocialMediaAccountRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationSocialMediaAccountNotFound;

            entity.IntegrationId = request.IntegrationId;
            entity.SocialMediaAccountId = request.SocialMediaAccountId;
            entity.UserId = request.UserId;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.IntegrationSocialMediaAccountNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static IntegrationSocialMediaAccountResponse MapToResponse(IntegrationSocialMediaAccount x)
        {
            return new IntegrationSocialMediaAccountResponse(
                x.Id, x.IntegrationId, x.SocialMediaAccountId, x.UserId,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
