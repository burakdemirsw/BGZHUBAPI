using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Plan;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Subscription
{
    public class PlanService : IPlanService
    {
        private readonly IPlanRepository _repository;

        public PlanService(IPlanRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<PlanResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(p => p.Name.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
                "pricemonthly" => request.SortDescending ? query.OrderByDescending(p => p.PriceMonthly) : query.OrderBy(p => p.PriceMonthly),
                "createddate" => request.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderBy(p => p.SortOrder)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<PlanResponse>.Create(
                items.Select(MapToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<List<PlanResponse>> GetActivePlansAsync()
        {
            var plans = await _repository
                .GetWhere(p => p.IsActive, tracking: false)
                .OrderBy(p => p.SortOrder)
                .ToListAsync();

            return plans.Select(MapToResponse).ToList();
        }

        public async Task<PlanResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(p => p.Id == id, tracking: false)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.PlanNotFound;

            return MapToResponse(entity);
        }

        public async Task<PlanResponse> CreateAsync(CreatePlanRequest request)
        {
            var entity = new Plan
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                PriceMonthly = request.PriceMonthly,
                PriceYearly = request.PriceYearly,
                CurrencyCode = request.CurrencyCode,
                MaxMessageCount = request.MaxMessageCount,
                MaxConnectedWebsites = request.MaxConnectedWebsites,
                MaxUserCount = request.MaxUserCount,
                MaxConnectedSocialMediaAccountCount = request.MaxConnectedSocialMediaAccountCount,
                SortOrder = request.SortOrder,
                IsActive = true,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdatePlanRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.PlanNotFound;

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.PriceMonthly = request.PriceMonthly;
            entity.PriceYearly = request.PriceYearly;
            entity.CurrencyCode = request.CurrencyCode;
            entity.MaxMessageCount = request.MaxMessageCount;
            entity.MaxConnectedWebsites = request.MaxConnectedWebsites;
            entity.MaxUserCount = request.MaxUserCount;
            entity.MaxConnectedSocialMediaAccountCount = request.MaxConnectedSocialMediaAccountCount;
            entity.SortOrder = request.SortOrder;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.PlanNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static PlanResponse MapToResponse(Plan entity) => new(
            entity.Id,
            entity.Name,
            entity.Description,
            entity.PriceMonthly,
            entity.PriceYearly,
            entity.CurrencyCode,
            entity.MaxMessageCount,
            entity.MaxConnectedWebsites,
            entity.MaxUserCount,
            entity.MaxConnectedSocialMediaAccountCount,
            entity.SortOrder,
            entity.IsActive,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
