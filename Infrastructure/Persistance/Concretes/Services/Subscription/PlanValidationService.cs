using System;
using System.Linq;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Subscription
{
    /// <summary>
    /// Aktif abonelik planının limitlerini doğrulayan servis.
    /// </summary>
    public class PlanValidationService : IPlanValidationService
    {
        private readonly ISubscriptionRepository _subscriptionRepository;
        private readonly IUserRepository _userRepository;
        private readonly IMessageRepository _messageRepository;
        private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntSmaRepository;

        public PlanValidationService(
            ISubscriptionRepository subscriptionRepository,
            IUserRepository userRepository,
            IMessageRepository messageRepository,
            IUserIntegrationUserSocialMediaAccountRepository userIntSmaRepository)
        {
            _subscriptionRepository = subscriptionRepository;
            _userRepository = userRepository;
            _messageRepository = messageRepository;
            _userIntSmaRepository = userIntSmaRepository;
        }

        /// <inheritdoc />
        public async Task ValidateMaxUserCountAsync(Guid companyId)
        {
            var plan = await GetActivePlanAsync(companyId);

            var currentUserCount = await _userRepository
                .GetWhere(u => u.CompanyId == companyId && !u.IsBlocked, tracking: false)
                .CountAsync();

            if (currentUserCount >= plan.MaxUserCount)
                throw AppErrors.MaxUserCountExceeded;
        }

        /// <inheritdoc />
        public async Task ValidateMaxMessageCountAsync(Guid companyId)
        {
            var plan = await GetActivePlanAsync(companyId);

            var subscription = await GetActiveSubscriptionAsync(companyId);

            var currentMessageCount = await _messageRepository
                .GetWhere(m => m.Conversation != null
                    && m.Conversation.CompanyId == companyId
                    && m.CreatedDate >= subscription.StartDate
                    && m.CreatedDate <= subscription.EndDate, tracking: false)
                .CountAsync();

            if (currentMessageCount >= plan.MaxMessageCount)
                throw AppErrors.MaxMessageCountExceeded;
        }

        /// <inheritdoc />
        public async Task ValidateMaxConnectedWebsitesAsync(Guid companyId)
        {
            var plan = await GetActivePlanAsync(companyId);

            var currentWebsiteCount = await _userIntSmaRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Select(x => x.UserSocialMediaAccountId)
                .Distinct()
                .CountAsync();

            if (currentWebsiteCount >= plan.MaxConnectedWebsites)
                throw AppErrors.MaxConnectedWebsitesExceeded;
        }

        /// <inheritdoc />
        public async Task ValidateMaxConnectedSocialMediaAccountCountAsync(Guid companyId)
        {
            var plan = await GetActivePlanAsync(companyId);

            var currentSmaCount = await _userIntSmaRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Select(x => x.UserSocialMediaAccountId)
                .Distinct()
                .CountAsync();

            if (currentSmaCount >= plan.MaxConnectedSocialMediaAccountCount)
                throw AppErrors.MaxConnectedSocialMediaAccountCountExceeded;
        }

        /// <summary>
        /// Şirketin aktif ve süresi dolmamış aboneliğinin planını döner.
        /// </summary>
        private async Task<Domain.Entities.Plan> GetActivePlanAsync(Guid companyId)
        {
            var subscription = await GetActiveSubscriptionAsync(companyId);
            return subscription.Plan!;
        }

        /// <summary>
        /// Şirketin aktif ve süresi dolmamış aboneliğini döner.
        /// </summary>
        private async Task<Domain.Entities.Subscription> GetActiveSubscriptionAsync(Guid companyId)
        {
            var subscription = await _subscriptionRepository
                .GetWhere(s => s.CompanyId == companyId && s.IsActive && !s.IsCancelled, tracking: false)
                .Include(s => s.Plan)
                .FirstOrDefaultAsync();

            if (subscription is null)
                throw AppErrors.NoActiveSubscription;

            if (subscription.EndDate < DateTime.Now)
                throw AppErrors.SubscriptionExpired;

            return subscription;
        }
    }
}
