using System;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.SubscriptionUsage;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Subscription
{
    public class SubscriptionUsageService : ISubscriptionUsageService
    {
        private readonly ISubscriptionUsageRepository _repository;

        public SubscriptionUsageService(ISubscriptionUsageRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<SubscriptionUsageResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false)
                .Include(u => u.Company)
                .AsQueryable();

            if (request.CompanyId != Guid.Empty)
            {
                query = query.Where(u => u.CompanyId == request.CompanyId);
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "periodstart" => request.SortDescending ? query.OrderByDescending(u => u.PeriodStart) : query.OrderBy(u => u.PeriodStart),
                _ => query.OrderByDescending(u => u.PeriodStart)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<SubscriptionUsageResponse>.Create(
                items.Select(MapToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<SubscriptionUsageResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(u => u.Id == id, tracking: false)
                .Include(u => u.Company)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.SubscriptionUsageNotFound;

            return MapToResponse(entity);
        }

        public async Task<SubscriptionUsageResponse?> GetCurrentByCompanyIdAsync(Guid companyId)
        {
            var now = DateTime.UtcNow;
            var entity = await _repository
                .GetWhere(u => u.CompanyId == companyId && u.PeriodStart <= now && u.PeriodEnd >= now, tracking: false)
                .Include(u => u.Company)
                .FirstOrDefaultAsync();

            return entity is null ? null : MapToResponse(entity);
        }

        public async Task<SubscriptionUsageResponse> CreateAsync(CreateSubscriptionUsageRequest request)
        {
            var entity = new SubscriptionUsage
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                SubscriptionId = request.SubscriptionId,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                UsedChatCount = 0,
                UsedMarketplaceReplyCount = 0,
                UsedChannelCount = 0,
                UsedUserCount = 0,
                UsedProductCount = 0,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateSubscriptionUsageRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionUsageNotFound;

            entity.UsedChatCount = request.UsedChatCount;
            entity.UsedMarketplaceReplyCount = request.UsedMarketplaceReplyCount;
            entity.UsedChannelCount = request.UsedChannelCount;
            entity.UsedUserCount = request.UsedUserCount;
            entity.UsedProductCount = request.UsedProductCount;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionUsageNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static SubscriptionUsageResponse MapToResponse(SubscriptionUsage entity) => new(
            entity.Id,
            entity.CompanyId,
            entity.Company?.Name,
            entity.SubscriptionId,
            entity.PeriodStart,
            entity.PeriodEnd,
            entity.UsedChatCount,
            entity.UsedMarketplaceReplyCount,
            entity.UsedChannelCount,
            entity.UsedUserCount,
            entity.UsedProductCount,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
