using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Dashboard;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly ICustomerRepository _customerRepository;
        private readonly IProductRepository _productRepository;
        private readonly IOrderRepository _orderRepository;
        private readonly IOrderItemRepository _orderItemRepository;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntSmaRepository;
        private readonly IAiRequestLogRepository _aiRequestLogRepository;
        private readonly ISubscriptionRepository _subscriptionRepository;
        private readonly IConversationRepository _conversationRepository;

        public DashboardService(
            ICustomerRepository customerRepository,
            IProductRepository productRepository,
            IOrderRepository orderRepository,
            IOrderItemRepository orderItemRepository,
            IIntegrationUserRepository integrationUserRepository,
            IUserIntegrationUserSocialMediaAccountRepository userIntSmaRepository,
            IAiRequestLogRepository aiRequestLogRepository,
            ISubscriptionRepository subscriptionRepository,
            IConversationRepository conversationRepository)
        {
            _customerRepository = customerRepository;
            _productRepository = productRepository;
            _orderRepository = orderRepository;
            _orderItemRepository = orderItemRepository;
            _integrationUserRepository = integrationUserRepository;
            _userIntSmaRepository = userIntSmaRepository;
            _aiRequestLogRepository = aiRequestLogRepository;
            _subscriptionRepository = subscriptionRepository;
            _conversationRepository = conversationRepository;
        }

        public async Task<MonthlySummaryResponse> GetMonthlySummaryAsync(Guid companyId)
        {
            var now = DateTime.Now;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var customerCount = await _customerRepository
                .GetWhere(c => c.CompanyId == companyId && c.CreatedDate >= monthStart, tracking: false)
                .CountAsync();

            var productCount = await _productRepository
                .GetWhere(p => p.CompanyId == companyId && p.CreatedDate >= monthStart, tracking: false)
                .CountAsync();

            var orders = _orderRepository
                .GetWhere(o => o.CompanyId == companyId && o.CreatedDate >= monthStart && !o.IsCancel, tracking: false);

            var orderCount = await orders.CountAsync();

            var totalRevenue = await orders
                .SelectMany(o => o.OrderItems)
                .SumAsync(oi => oi.TotalPrice);

            return new MonthlySummaryResponse(customerCount, productCount, orderCount, totalRevenue);
        }

        public async Task<DailySalesResponse> GetDailySalesAsync(Guid companyId, int days = 7)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            var startDate = today.AddDays(-(days - 1));

            var orders = await _orderRepository
                .GetWhere(o => o.CompanyId == companyId
                    && o.OrderDate >= startDate
                    && o.OrderDate <= today
                    && !o.IsCancel, tracking: false)
                .Include(o => o.OrderItems)
                .ToListAsync();

            var grouped = orders
                .GroupBy(o => o.OrderDate)
                .ToDictionary(g => g.Key, g => new
                {
                    Count = g.Count(),
                    Revenue = g.SelectMany(o => o.OrderItems).Sum(oi => oi.TotalPrice)
                });

            var items = new List<DailySalesItem>();
            for (var date = startDate; date <= today; date = date.AddDays(1))
            {
                if (grouped.TryGetValue(date, out var data))
                    items.Add(new DailySalesItem(date, data.Count, data.Revenue));
                else
                    items.Add(new DailySalesItem(date, 0, 0m));
            }

            return new DailySalesResponse(days, items);
        }

        public async Task<IntegrationCountsResponse> GetIntegrationCountsAsync(Guid companyId)
        {
            var integrationUserCount = await _integrationUserRepository
                .GetWhere(iu => iu.CompanyId == companyId && !iu.IsBlocked, tracking: false)
                .CountAsync();

            var socialMediaAccountCount = await _userIntSmaRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Select(x => x.UserSocialMediaAccountId)
                .Distinct()
                .CountAsync();

            return new IntegrationCountsResponse(integrationUserCount, socialMediaAccountCount);
        }

        public async Task<DailyAiRepliesResponse> GetDailyAiRepliesAsync(Guid companyId, int days = 7)
        {
            var now = DateTime.Now;
            var startUtc = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc)
                .AddDays(-(days - 1));

            var logs = await _aiRequestLogRepository
                .GetWhere(l => l.CompanyId == companyId
                    && l.IsSuccess
                    && l.CreatedDate >= startUtc, tracking: false)
                .ToListAsync();

            var grouped = logs
                .GroupBy(l => DateOnly.FromDateTime(l.CreatedDate))
                .ToDictionary(g => g.Key, g => g.Count());

            var today = DateOnly.FromDateTime(now);
            var start = DateOnly.FromDateTime(startUtc);

            var items = new List<DailyAiReplyItem>();
            for (var date = start; date <= today; date = date.AddDays(1))
            {
                grouped.TryGetValue(date, out var count);
                items.Add(new DailyAiReplyItem(date, count));
            }

            return new DailyAiRepliesResponse(days, items);
        }

        public async Task<SubscriptionSummaryResponse> GetSubscriptionSummaryAsync(Guid companyId)
        {
            var subscription = await _subscriptionRepository
                .GetWhere(s => s.CompanyId == companyId && s.IsActive, tracking: false)
                .Include(s => s.Plan)
                .OrderByDescending(s => s.CreatedDate)
                .FirstOrDefaultAsync();

            if (subscription is null)
            {
                return new SubscriptionSummaryResponse(
                    null, null, null, null,
                    false, 0, 0, 0);
            }

            return new SubscriptionSummaryResponse(
                subscription.Id,
                subscription.Plan?.Name,
                subscription.StartDate,
                subscription.EndDate,
                subscription.IsActive,
                subscription.TotalMessageLimit,
                subscription.UsedMessageCount,
                subscription.RemainMessageCount);
        }

        public async Task<DailyConversationsResponse> GetDailyConversationsAsync(Guid companyId, int days = 7)
        {
            var now = DateTime.UtcNow;
            var startUtc = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc)
                .AddDays(-(days - 1));

            var conversations = await _conversationRepository
                .GetWhere(c => c.CompanyId == companyId
                    && c.CreatedDate >= startUtc
                    && !c.IsBlocked, tracking: false)
                .ToListAsync();

            var grouped = conversations
                .GroupBy(c => DateOnly.FromDateTime(c.CreatedDate))
                .ToDictionary(g => g.Key, g => g.Count());

            var today = DateOnly.FromDateTime(now);
            var start = DateOnly.FromDateTime(startUtc);

            var items = new List<DailyConversationItem>();
            for (var date = start; date <= today; date = date.AddDays(1))
            {
                grouped.TryGetValue(date, out var count);
                items.Add(new DailyConversationItem(date, count));
            }

            return new DailyConversationsResponse(days, items);
        }
    }
}
