using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Billing;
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
        private readonly ISubscriptionMailer _subscriptionMailer;
        private readonly IAiCreditService _aiCreditService;

        public SubscriptionService(
            ISubscriptionRepository repository,
            ISubscriptionMailer subscriptionMailer,
            IAiCreditService aiCreditService)
        {
            _repository = repository;
            _subscriptionMailer = subscriptionMailer;
            _aiCreditService = aiCreditService;
        }

        public async Task<PagedResult<SubscriptionResponse>> GetPagedAsync(PaginationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var query = _repository.GetAll(tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan!).ThenInclude(p => p.PlanApps)
                .AsQueryable();

            // Şirket verilmezse bütün şirketler listelenir (uç yalnız Sistem Yöneticisi'ne açıktır)
            if (request.CompanyId != Guid.Empty)
                query = query.Where(s => s.CompanyId == request.CompanyId);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.Trim();
                query = query.Where(s => s.Company!.Name.Contains(searchTerm) || s.Plan!.Name.Contains(searchTerm));
            }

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

            var current = items.Where(s => s.IsActive && !s.IsCancelled).Select(s => s.CompanyId).ToHashSet();
            var credits = await _aiCreditService.GetStatusesAsync(current);

            return PagedResult<SubscriptionResponse>.Create(
                items.Select(s => MapToResponse(s) with
                {
                    AiCredit = s.IsActive && !s.IsCancelled && s.Plan!.PlanApps.Any(a => AppCodes.UsesAi(a.AppCode))
                        ? credits.GetValueOrDefault(s.CompanyId)
                        : null
                }).ToList(),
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

        public async Task CancelAsync(Guid id, Guid cancelledUserId)
        {
            var entity = await _repository
                .GetWhere(s => s.Id == id, tracking: true)
                .Include(s => s.Plan)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            entity.IsActive = false;
            entity.IsCancelled = true;
            entity.CancelledDate = DateTime.Now;
            entity.CancelledUserId = cancelledUserId;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();

            await _subscriptionMailer.CancelledAsync(entity.Id);
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════
        // Mapping
        // ══════════════════════════════════════════════════════════════════════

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
            entity.TotalMessageLimit,
            entity.UsedMessageCount,
            entity.RemainMessageCount,
            entity.CreatedDate,
            entity.UpdatedDate,
            entity.BillingPeriod);
    }
}
