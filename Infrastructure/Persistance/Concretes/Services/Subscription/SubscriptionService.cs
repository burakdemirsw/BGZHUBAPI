using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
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
        private readonly IPlanRepository _planRepository;
        private readonly IMailSettingService _mailSettingService;
        private readonly IUserRepository _userRepository;
        private readonly IAiCreditService _aiCreditService;

        public SubscriptionService(
            ISubscriptionRepository repository,
            IPlanRepository planRepository,
            IMailSettingService mailSettingService,
            IUserRepository userRepository,
            IAiCreditService aiCreditService)
        {
            _repository = repository;
            _planRepository = planRepository;
            _mailSettingService = mailSettingService;
            _userRepository = userRepository;
            _aiCreditService = aiCreditService;
        }

        public async Task<PagedResult<SubscriptionResponse>> GetPagedAsync(PaginationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var query = _repository.GetAll(tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan)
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
                    AiCredit = s.IsActive && !s.IsCancelled ? credits.GetValueOrDefault(s.CompanyId) : null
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
            if (request.CompanyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            if (request.PlanId == Guid.Empty)
                throw AppErrors.PlanNotFound;

            if (request.StartDate == default)
                throw AppErrors.SubscriptionStartDateRequired;

            if (request.EndDate == default || request.EndDate <= request.StartDate)
                throw AppErrors.SubscriptionEndDateInvalid;

            if (request.TotalMessageLimit <= 0)
                throw AppErrors.SubscriptionTotalLimitInvalid;

            await EnsureTrialNotUsedAsync(request.CompanyId, request.PlanId);

            var entity = new Domain.Entities.Subscription
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                PlanId = request.PlanId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                TotalMessageLimit = request.TotalMessageLimit,
                UsedMessageCount = 0,
                RemainMessageCount = request.TotalMessageLimit,
                IsActive = true,
                IsCancelled = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        /// <summary>Deneme paketini bir şirket yalnız bir kez kullanabilir (biten / iptal edilen abonelikler dahil).</summary>
        private async Task EnsureTrialNotUsedAsync(Guid companyId, Guid planId)
        {
            var alreadyUsed = await _repository
                .GetWhere(s => s.CompanyId == companyId && s.PlanId == planId && s.Plan!.IsTrial, tracking: false)
                .AnyAsync();

            if (alreadyUsed)
                throw AppErrors.SubscriptionStarterPlanOnlyOnce;
        }

        public async Task UpdateAsync(Guid id, UpdateSubscriptionRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            if (request.CompanyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            if (request.PlanId == Guid.Empty)
                throw AppErrors.PlanNotFound;

            if (request.StartDate == default)
                throw AppErrors.SubscriptionStartDateRequired;

            if (request.EndDate == default || request.EndDate <= request.StartDate)
                throw AppErrors.SubscriptionEndDateInvalid;

            if (request.TotalMessageLimit < 0)
                throw AppErrors.SubscriptionTotalLimitInvalid;

            if (request.UsedMessageCount < 0)
                throw AppErrors.SubscriptionUsedCountInvalid;

            if (request.RemainMessageCount < 0)
                throw AppErrors.SubscriptionRemainCountInvalid;

            entity.CompanyId = request.CompanyId;
            entity.PlanId = request.PlanId;
            entity.StartDate = request.StartDate;
            entity.EndDate = request.EndDate;
            entity.IsActive = request.IsActive;
            entity.IsCancelled = request.IsCancelled;
            entity.CancelledDate = request.CancelledDate;
            entity.CancelledUserId = request.CancelledUserId;
            entity.TotalMessageLimit = request.TotalMessageLimit;
            entity.UsedMessageCount = request.UsedMessageCount;
            entity.RemainMessageCount = request.RemainMessageCount;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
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

            await SendSubsCancelledMailToUserAsync(
                entity.CompanyId,
                entity.Plan?.Name ?? "-",
                entity.CancelledDate.Value,
                entity.EndDate);
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.SubscriptionNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task<SubscriptionResponse> ChangeSubscriptionAsync(ChangeSubscriptionRequest request)
        {
            if (request.CompanyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            if (request.NewPlanId == Guid.Empty)
                throw AppErrors.PlanNotFound;

            // 1. CompanyId ile aktif aboneliği bul
            var currentSubscription = await _repository
                .GetWhere(s => s.CompanyId == request.CompanyId && s.IsActive && !s.IsCancelled, tracking: true)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.NoActiveSubscription;

            // 2. Yeni planı bul ve MaxMessageCount'u al
            var newPlan = await _planRepository
                .GetWhere(p => p.Id == request.NewPlanId && p.IsActive, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.PlanNotFound;

            // 3. Mevcut plan ile aynı plana geçiş engellensin
            if (currentSubscription.PlanId == request.NewPlanId)
                throw AppErrors.SubscriptionSamePlanNotAllowed;

            await EnsureTrialNotUsedAsync(request.CompanyId, request.NewPlanId);

            // 3. Kalan mesaj hakkını hesapla
            var remainingMessages = Math.Max(0, currentSubscription.RemainMessageCount);

            // 4. Eski aboneliği iptal et
            currentSubscription.IsActive = false;
            currentSubscription.IsCancelled = true;
            currentSubscription.CancelledDate = DateTime.Now;
            currentSubscription.UpdatedDate = DateTime.Now;

            _repository.Update(currentSubscription);

            // 5. Yeni abonelik oluştur (kalan hak + yeni plan limiti)
            var now = DateTime.Now;
            var newTotalLimit = newPlan.MaxMessageCount + remainingMessages;

            if (newTotalLimit <= 0)
                throw AppErrors.SubscriptionTotalLimitInvalid;

            if (request.CompanyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            if (request.NewPlanId == Guid.Empty)
                throw AppErrors.PlanNotFound;

            var newSubscription = new Domain.Entities.Subscription
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                PlanId = request.NewPlanId,
                StartDate = now,
                EndDate = now.AddMonths(1),
                TotalMessageLimit = newTotalLimit,
                UsedMessageCount = 0,
                RemainMessageCount = newTotalLimit,
                IsActive = true,
                IsCancelled = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _repository.AddAsync(newSubscription);
            await _repository.SaveChangesAsync();

            // Eski plan adını al
            var oldPlan = await _planRepository
                .GetWhere(p => p.Id == currentSubscription.PlanId, tracking: false)
                .FirstOrDefaultAsync();

            await SendSubsChangedMailToUserAsync(
                request.CompanyId,
                oldPlan?.Name ?? "-",
                newPlan.Name,
                newSubscription.StartDate);

            return MapToResponse(newSubscription);
        }

        // ══════════════════════════════════════════════════════════════════════
        // Mail Helpers
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Abonelik değiştirildiğinde şirketin yönetici kullanıcısına bildirim maili gönderir.
        /// </summary>
        private async Task SendSubsChangedMailToUserAsync(
            Guid companyId, string previousPlan, string newPlan, DateTime effectiveDate)
        {
            try
            {
                var user = await GetCompanyManagerAsync(companyId);
                if (user is null) return;

                var defaultSetting = await GetDefaultMailSettingAsync();
                if (defaultSetting is null) return;

                await _mailSettingService.SendSubsChangedMailAsync(new SendSubsChangedMailRequest(
                    MailSettingId: defaultSetting.Id,
                    To: user.Email,
                    UserName: $"{user.Name} {user.LastName}",
                    PreviousPlan: previousPlan,
                    NewPlan: newPlan,
                    EffectiveDate: effectiveDate.ToString("dd.MM.yyyy"),
                    DetailUrl: "#"));
            }
            catch
            {
                // Mail gönderimi başarısız olsa bile abonelik işlemi engellenmez
            }
        }

        /// <summary>
        /// Abonelik iptal edildiğinde şirketin yönetici kullanıcısına bildirim maili gönderir.
        /// </summary>
        private async Task SendSubsCancelledMailToUserAsync(
            Guid companyId, string planName, DateTime cancellationDate, DateTime endDate)
        {
            try
            {
                var user = await GetCompanyManagerAsync(companyId);
                if (user is null) return;

                var defaultSetting = await GetDefaultMailSettingAsync();
                if (defaultSetting is null) return;

                await _mailSettingService.SendSubsCancelledMailAsync(new SendSubsCancelledMailRequest(
                    MailSettingId: defaultSetting.Id,
                    To: user.Email,
                    UserName: $"{user.Name} {user.LastName}",
                    PlanName: planName,
                    CancellationDate: cancellationDate.ToString("dd.MM.yyyy"),
                    EndDate: endDate.ToString("dd.MM.yyyy"),
                    DetailUrl: "#"));
            }
            catch
            {
                // Mail gönderimi başarısız olsa bile abonelik işlemi engellenmez
            }
        }

        /// <summary>
        /// Şirketin yönetici (M) kullanıcısını getirir.
        /// </summary>
        private async Task<Domain.Entities.User?> GetCompanyManagerAsync(Guid companyId)
        {
            return await _userRepository
                .GetWhere(u => u.CompanyId == companyId && u.UserTypeCode == "M" && !u.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();
        }

        /// <summary>
        /// Varsayılan (IsFirst &amp;&amp; !IsBlocked) mail ayarını getirir.
        /// </summary>
        private async Task<MailSettingResponse?> GetDefaultMailSettingAsync()
        {
            var allSettings = await _mailSettingService.GetAllAsync();
            return allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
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

        public async Task<CompanySubscriptionDetailResponse> GetCompanySubscriptionDetailAsync(Guid companyId)
        {
            if (companyId == Guid.Empty)
                throw AppErrors.CompanyNotFound;

            // Aktif aboneliği; Plan, Company, Payments ve Usages ile birlikte çek
            var subscription = await _repository
                .GetWhere(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled, tracking: false)
                .Include(s => s.Company)
                .Include(s => s.Plan)
                .Include(s => s.SubscriptionPayments.OrderByDescending(p => p.PaymentDate))
                .Include(s => s.SubscriptionUsages.OrderByDescending(u => u.PeriodStart))
                .FirstOrDefaultAsync();

            // Aktif abonelik yoksa sadece temel bilgiyle dön
            if (subscription is null)
            {
                return new CompanySubscriptionDetailResponse(
                    CompanyId: companyId,
                    CompanyName: null,
                    HasActiveSubscription: false,
                    SubscriptionId: null,
                    SubscriptionStartDate: null,
                    SubscriptionEndDate: null,
                    IsCancelled: null,
                    CancelledDate: null,
                    TotalMessageLimit: 0,
                    UsedMessageCount: 0,
                    RemainMessageCount: 0,
                    UsagePercentage: 0,
                    DaysRemaining: 0,
                    Plan: null,
                    Payments: [],
                    Usages: []);
            }

            var plan = subscription.Plan;
            var daysRemaining = Math.Max(0, (subscription.EndDate - DateTime.Now).Days);
            var usagePercentage = subscription.TotalMessageLimit > 0
                ? Math.Round((double)subscription.UsedMessageCount / subscription.TotalMessageLimit * 100, 2)
                : 0;

            var planDetail = plan is null ? null : new PlanDetailInfo(
                PlanId: plan.Id,
                Name: plan.Name,
                Description: plan.Description,
                PriceMonthly: plan.PriceMonthly,
                PriceYearly: plan.PriceYearly,
                CurrencyCode: plan.CurrencyCode,
                MaxMessageCount: plan.MaxMessageCount,
                MaxConnectedWebsites: plan.MaxConnectedWebsites,
                MaxUserCount: plan.MaxUserCount,
                MaxConnectedSocialMediaAccountCount: plan.MaxConnectedSocialMediaAccountCount,
                IsActive: plan.IsActive);

            var payments = subscription.SubscriptionPayments
                .Select(p => new SubscriptionPaymentInfo(
                    Id: p.Id,
                    Amount: p.Amount,
                    Currency: p.Currency,
                    PaymentMethod: p.PaymentMethod,
                    PaymentDate: p.PaymentDate,
                    IsSuccess: p.IsSuccess,
                    ErrorMessage: p.ErrorMessage))
                .ToList();

            var usages = subscription.SubscriptionUsages
                .Select(u => new SubscriptionUsageInfo(
                    Id: u.Id,
                    PeriodStart: u.PeriodStart,
                    PeriodEnd: u.PeriodEnd,
                    UsedMessage: u.UsedMessage))
                .ToList();

            return new CompanySubscriptionDetailResponse(
                CompanyId: companyId,
                CompanyName: subscription.Company?.Name,
                HasActiveSubscription: true,
                SubscriptionId: subscription.Id,
                SubscriptionStartDate: subscription.StartDate,
                SubscriptionEndDate: subscription.EndDate,
                IsCancelled: subscription.IsCancelled,
                CancelledDate: subscription.CancelledDate,
                TotalMessageLimit: subscription.TotalMessageLimit,
                UsedMessageCount: subscription.UsedMessageCount,
                RemainMessageCount: subscription.RemainMessageCount,
                UsagePercentage: usagePercentage,
                DaysRemaining: daysRemaining,
                Plan: planDetail,
                Payments: payments,
                Usages: usages);
        }
    }
}
