#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Plan;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Concretes.Services.Billing;
using Persistance.Context;

namespace Persistance.Concretes.Services.Subscription
{
    public class PlanService(
        AIMessageDbContext context,
        IHomeContentService homeContentService,
        IAiCreditSettingsService creditSettings) : IPlanService
    {
        private const int MaxNameLength = 100;
        private const int MaxAppCodeLength = 50;

        public async Task<PagedResult<PlanResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = context.Plans.AsNoTracking().Include(p => p.PlanApps).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.Trim();
                query = query.Where(p => p.Name.Contains(searchTerm) || p.Code!.Contains(searchTerm));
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

            var setting = await creditSettings.GetAsync();
            return PagedResult<PlanResponse>.Create(items.Select(p => MapToResponse(p, setting)).ToList(), request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<List<PlanResponse>> GetActivePlansAsync()
        {
            var plans = await context.Plans.AsNoTracking()
                .Include(p => p.PlanApps)
                .Where(p => p.IsActive)
                .OrderBy(p => p.SortOrder)
                .ToListAsync();

            var setting = await creditSettings.GetAsync();
            return plans.Select(p => MapToResponse(p, setting)).ToList();
        }

        public async Task<PlanResponse> GetByIdAsync(Guid id) =>
            MapToResponse(await context.Plans.AsNoTracking().Include(p => p.PlanApps).FirstOrDefaultAsync(p => p.Id == id)
                ?? throw AppErrors.PlanNotFound, await creditSettings.GetAsync());

        public async Task<PlanResponse> CreateAsync(CreatePlanRequest request)
        {
            var now = DateTime.Now;
            var entity = new Plan { Id = Guid.NewGuid(), IsActive = true, CreatedDate = now };
            var setting = await creditSettings.GetAsync();
            Apply(entity, request, setting);
            SyncApps(entity, request.AppCodes);
            entity.Code = request.Code is null ? await NextCodeAsync() : await ResolveCodeAsync(entity.Id, request.Code);

            context.Plans.Add(entity);
            await context.SaveChangesAsync();
            homeContentService.Invalidate();

            return MapToResponse(entity, setting);
        }

        public async Task UpdateAsync(Guid id, UpdatePlanRequest request)
        {
            var entity = await context.Plans.Include(p => p.PlanApps).FirstOrDefaultAsync(p => p.Id == id)
                ?? throw AppErrors.PlanNotFound;

            Apply(entity, new CreatePlanRequest(
                request.Name, request.Description, request.PriceMonthly, request.PriceYearly, request.CurrencyCode, request.MonthlyAiCredits,
                request.MaxConnectedWebsites, request.MaxUserCount, request.MaxConnectedSocialMediaAccountCount, request.SortOrder,
                request.AppCodes, request.IsTrial, request.TrialDays, request.IsCustomPrice, request.IsAiCreditUnlimited), await creditSettings.GetAsync());
            SyncApps(entity, request.AppCodes);
            if (request.Code is not null)
                entity.Code = await ResolveCodeAsync(id, request.Code);
            entity.IsActive = request.IsActive;

            await context.SaveChangesAsync();
            homeContentService.Invalidate();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await context.Plans.FirstOrDefaultAsync(p => p.Id == id) ?? throw AppErrors.PlanNotFound;
            if (await context.Subscriptions.AnyAsync(s => s.PlanId == id) || await context.SubscriptionPayments.AnyAsync(p => p.PlanId == id)
                || await context.SubscriptionPaymentItems.AnyAsync(i => i.PlanId == id))
                throw AppErrors.PlanInUse;

            context.Plans.Remove(entity);
            await context.SaveChangesAsync();
            homeContentService.Invalidate();
        }

        private static void Apply(Plan entity, CreatePlanRequest request, AiCreditSetting setting)
        {
            var name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > MaxNameLength || request.PriceMonthly < 0 || request.PriceYearly < 0 || request.MonthlyAiCredits < 0
                || request.MaxConnectedWebsites < 0 || request.MaxUserCount < 0 || request.MaxConnectedSocialMediaAccountCount < 0
                || request.TrialDays < 0)
                throw AppErrors.PlanInvalid;

            entity.Name = name;
            entity.Description = request.Description?.Trim() ?? string.Empty;
            entity.PriceMonthly = request.PriceMonthly;
            entity.PriceYearly = request.PriceYearly;
            entity.CurrencyCode = BillingCurrencies.Normalize(request.CurrencyCode);
            entity.MonthlyAiCreditUsd = AiCreditCalculator.ToUsd(request.MonthlyAiCredits, setting);
            entity.MaxConnectedWebsites = request.MaxConnectedWebsites;
            entity.MaxUserCount = request.MaxUserCount;
            entity.MaxConnectedSocialMediaAccountCount = request.MaxConnectedSocialMediaAccountCount;
            entity.SortOrder = request.SortOrder;
            entity.IsTrial = request.IsTrial;
            entity.TrialDays = request.IsTrial ? request.TrialDays : 0;
            entity.IsCustomPrice = request.IsCustomPrice;
            entity.IsAiCreditUnlimited = request.IsAiCreditUnlimited;
            entity.UpdatedDate = DateTime.Now;
        }

        /// <summary>Başka bir lisansta ya da AI kredisinde kullanılmayan, geçerli ürün kodu.</summary>
        private async Task<string> ResolveCodeAsync(Guid planId, string requestedCode)
        {
            var code = ProductCodes.Normalize(requestedCode);
            var owner = await context.Plans.Where(p => p.Id != planId && p.Code == code).Select(p => p.Name).FirstOrDefaultAsync();
            if (owner is null && string.Equals((await creditSettings.GetAsync()).ProductCode, code, StringComparison.OrdinalIgnoreCase))
                owner = "AI kredisi";
            return owner is null ? code : throw AppErrors.ProductCodeInUse(code, owner);
        }

        private async Task<string> NextCodeAsync() =>
            ProductCodes.NextLicenceCode(await context.Plans.Where(p => p.Code != null).Select(p => p.Code!).ToListAsync());

        /// <summary>Lisansın uygulamalarını gelen listeye eşitler; liste null ise dokunmaz. Uygulamasız lisans hiçbir şey açmaz.</summary>
        private void SyncApps(Plan entity, List<string>? appCodes)
        {
            if (appCodes is null)
                return;

            var codes = appCodes
                .Select(c => (c ?? string.Empty).Trim().ToUpperInvariant())
                .Where(c => c.Length is > 0 and <= MaxAppCodeLength)
                .ToHashSet();
            if (codes.Count == 0)
                throw AppErrors.PlanAppsRequired;

            context.PlanApps.RemoveRange(entity.PlanApps.Where(a => !codes.Contains(a.AppCode)).ToList());
            var now = DateTime.Now;
            foreach (var code in codes.Except(entity.PlanApps.Select(a => a.AppCode)).ToList())
                context.PlanApps.Add(new PlanApp { Id = Guid.NewGuid(), PlanId = entity.Id, AppCode = code, CreatedDate = now, UpdatedDate = now });
        }

        private static PlanResponse MapToResponse(Plan entity, AiCreditSetting setting) => new(
            entity.Id,
            entity.Name,
            entity.Description,
            entity.PriceMonthly,
            entity.PriceYearly,
            entity.CurrencyCode,
            AiCreditCalculator.ToCredits(entity.MonthlyAiCreditUsd, setting),
            AiCreditCalculator.ApproxAnswers(entity.MonthlyAiCreditUsd, setting),
            entity.MaxConnectedWebsites,
            entity.MaxUserCount,
            entity.MaxConnectedSocialMediaAccountCount,
            entity.SortOrder,
            entity.IsActive,
            entity.CreatedDate,
            entity.UpdatedDate,
            entity.PlanApps.Select(a => a.AppCode).Order().ToList(),
            entity.IsTrial,
            entity.TrialDays,
            entity.IsCustomPrice,
            entity.IsAiCreditUnlimited,
            entity.Code);
    }
}
