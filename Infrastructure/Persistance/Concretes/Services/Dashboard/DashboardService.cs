using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Dashboard;
using Application.Services;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Dashboard istatistik servisi - iskelet implementasyon.
    /// Ger�ek metrikler Nebim + AI log tablolar� �zerinden eklenecek.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        public Task<MonthlySummaryResponse> GetMonthlySummaryAsync(Guid companyId)
            => Task.FromResult(new MonthlySummaryResponse(0, 0, 0, 0m));

        public Task<DailySalesResponse> GetDailySalesAsync(Guid companyId, int days = 7)
            => Task.FromResult(new DailySalesResponse(days, new List<DailySalesItem>()));

        public Task<IntegrationCountsResponse> GetIntegrationCountsAsync(Guid companyId)
            => Task.FromResult(new IntegrationCountsResponse(0, 0));

        public Task<DailyAiRepliesResponse> GetDailyAiRepliesAsync(Guid companyId, int days = 7)
            => Task.FromResult(new DailyAiRepliesResponse(days, new List<DailyAiReplyItem>()));

        public Task<SubscriptionSummaryResponse> GetSubscriptionSummaryAsync(Guid companyId)
            => Task.FromResult(new SubscriptionSummaryResponse(
                SubscriptionId: null,
                PlanName: null,
                StartDate: null,
                EndDate: null,
                IsActive: false,
                TotalMessageLimit: 0,
                UsedMessageCount: 0,
                RemainMessageCount: 0));

        public Task<DailyConversationsResponse> GetDailyConversationsAsync(Guid companyId, int days = 7)
            => Task.FromResult(new DailyConversationsResponse(days, new List<DailyConversationItem>()));
    }
}
