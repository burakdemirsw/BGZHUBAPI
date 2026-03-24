using System;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Subscription;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Subscription
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly ISubscriptionRepository _repository;

        public SubscriptionService(ISubscriptionRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<SubscriptionResponse>> GetPagedAsync(PaginationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.CompanyId == Guid.Empty)
            {
                throw AppErrors.CompanyNotFound;
            }

            var query = _repository.GetAll(tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan)
                .AsQueryable();

            query = query.Where(s => s.CompanyId == request.CompanyId);

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "startdate" => request.SortDescending ? query.OrderByDescending(s => s.StartDate) : query.OrderBy(s => s.StartDate),
                "enddate" => request.SortDescending ? query.OrderByDescending(s => s.EndDate) : query.OrderBy(s => s.EndDate),
                _ => query.OrderByDescending(s => s.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<SubscriptionResponse>.Create(
                items.Select(MapToResponse).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<SubscriptionResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(s => s.Id == id, tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            return MapToResponse(entity);
        }

        public async Task<SubscriptionResponse?> GetActiveByCompanyIdAsync(Guid companyId)
        {
            var entity = await _repository
                .GetWhere(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled, tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan)
                .FirstOrDefaultAsync();

            return entity is null ? null : MapToResponse(entity);
        }

        public async Task<SubscriptionResponse> CreateAsync(CreateSubscriptionRequest request)
        {
            var entity = new Domain.Entities.Subscription
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                PlanId = request.PlanId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                IsActive = true,
                IsCancelled = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateSubscriptionRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            entity.CompanyId = request.CompanyId;
            entity.PlanId = request.PlanId;
            entity.StartDate = request.StartDate;
            entity.EndDate = request.EndDate;
            entity.IsActive = request.IsActive;
            entity.IsCancelled = request.IsCancelled;
            entity.CancelledDate = request.CancelledDate;
            entity.CancelledUserId = request.CancelledUserId;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task CancelAsync(Guid id, Guid cancelledUserId)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            entity.IsActive = false;
            entity.IsCancelled = true;
            entity.CancelledDate = DateTime.Now;
            entity.CancelledUserId = cancelledUserId;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static SubscriptionResponse MapToResponse(Domain.Entities.Subscription entity) => new(
            entity.Id,
            entity.CompanyId,
            entity.Company?.Name,
            entity.PlanId,
            entity.Plan?.Name,
            entity.StartDate,
            entity.EndDate,
            entity.IsActive,
            entity.IsCancelled,
            entity.CancelledDate,
            entity.CancelledUserId,
            entity.CreatedDate,
            entity.UpdatedDate);
    }
}
