using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Dashboard;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Dashboard istatistik servisi - iskelet implementasyon.
    /// Ger�ek metrikler Nebim + AI log tablolar� �zerinden eklenecek.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        private readonly IConversationRepository _conversationRepository;
        private readonly IMessageRepository _messageRepository;
        private readonly IAiRequestLogRepository _aiRequestLogRepository;

        public DashboardService(
            IConversationRepository conversationRepository,
            IMessageRepository messageRepository,
            IAiRequestLogRepository aiRequestLogRepository)
        {
            _conversationRepository = conversationRepository;
            _messageRepository = messageRepository;
            _aiRequestLogRepository = aiRequestLogRepository;
        }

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

        public async Task<ConversationUsageReportResponse> GetConversationUsageReportAsync(Guid companyId, DateTime startDate, DateTime endDate)
        {
            ValidateDateRange(startDate, endDate);

            var rangeStart = startDate.Date;
            var rangeEndExclusive = endDate.Date.AddDays(1);

            var aiLogsInRange = _aiRequestLogRepository
                .GetWhere(
                    x => x.CompanyId == companyId
                         && x.CreatedDate >= rangeStart
                         && x.CreatedDate < rangeEndExclusive,
                    tracking: false);

            var totalMetrics = await aiLogsInRange
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalConversationCount = g
                        .Where(x => x.ConversationId.HasValue)
                        .Select(x => x.ConversationId!.Value)
                        .Distinct()
                        .Count(),
                    TotalAiRequestCount = g.Count(),
                    TotalSuccessfulAiRequestCount = g.Count(x => x.IsSuccess),
                    TotalAiCostUsd = g.Sum(x => x.CostUsd ?? 0m)
                })
                .FirstOrDefaultAsync();

            var totalConversationCount = totalMetrics?.TotalConversationCount ?? 0;
            var totalMessageCount = 0;
            var totalAiRequestCount = totalMetrics?.TotalAiRequestCount ?? 0;
            var totalSuccessfulAiRequestCount = totalMetrics?.TotalSuccessfulAiRequestCount ?? 0;
            var totalFailedAiRequestCount = totalAiRequestCount - totalSuccessfulAiRequestCount;
            var totalAiCostUsd = totalMetrics?.TotalAiCostUsd ?? 0m;

            var aiDaily = await aiLogsInRange
                .GroupBy(x => x.CreatedDate.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    ConversationCount = g
                        .Where(x => x.ConversationId.HasValue)
                        .Select(x => x.ConversationId!.Value)
                        .Distinct()
                        .Count(),
                    SuccessfulAiRequestCount = g.Count(x => x.IsSuccess),
                    FailedAiRequestCount = g.Count(x => !x.IsSuccess),
                    AiCostUsd = g.Sum(x => x.CostUsd ?? 0m)
                })
                .ToListAsync();

            var aiDailyMap = aiDaily.ToDictionary(x => x.Date, x => x);

            var items = new List<ConversationUsageDailyItem>();
            for (var date = rangeStart; date < rangeEndExclusive; date = date.AddDays(1))
            {
                aiDailyMap.TryGetValue(date, out var aiItem);

                items.Add(new ConversationUsageDailyItem(
                    DateOnly.FromDateTime(date),
                    aiItem?.ConversationCount ?? 0,
                    0,
                    aiItem?.SuccessfulAiRequestCount ?? 0,
                    aiItem?.FailedAiRequestCount ?? 0,
                    aiItem?.AiCostUsd ?? 0m));
            }

            return new ConversationUsageReportResponse(
                StartDate: rangeStart,
                EndDate: rangeEndExclusive.AddTicks(-1),
                TotalConversationCount: totalConversationCount,
                TotalMessageCount: totalMessageCount,
                TotalAiRequestCount: totalAiRequestCount,
                TotalSuccessfulAiRequestCount: totalSuccessfulAiRequestCount,
                TotalFailedAiRequestCount: totalFailedAiRequestCount,
                TotalAiCostUsd: totalAiCostUsd,
                Items: items);
        }

        public async Task<UnansweredOperationsReportResponse> GetUnansweredOperationsReportAsync(Guid companyId, DateTime startDate, DateTime endDate, int limit = 100)
        {
            ValidateDateRange(startDate, endDate);

            if (limit <= 0)
                throw new ArgumentException("Limit sıfırdan büyük olmalıdır.", nameof(limit));

            var rangeStart = startDate.Date;
            var rangeEndExclusive = endDate.Date.AddDays(1);

            var companyConversationIds = _conversationRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Select(x => x.Id);

            var messagesByConversation = await _messageRepository
                .GetWhere(
                    x => x.ConversationId.HasValue
                         && companyConversationIds.Contains(x.ConversationId.Value)
                         && x.CreatedDate >= rangeStart
                         && x.CreatedDate < rangeEndExclusive,
                    tracking: false)
                .GroupBy(x => x.ConversationId!.Value)
                .Select(g => new
                {
                    ConversationId = g.Key,
                    MessageCount = g.Count(),
                    LastMessageDate = g.Max(x => x.CreatedDate)
                })
                .ToListAsync();

            var aiByConversation = await _aiRequestLogRepository
                .GetWhere(
                    x => x.CompanyId == companyId
                         && x.ConversationId.HasValue
                         && x.CreatedDate >= rangeStart
                         && x.CreatedDate < rangeEndExclusive,
                    tracking: false)
                .GroupBy(x => x.ConversationId!.Value)
                .Select(g => new
                {
                    ConversationId = g.Key,
                    SuccessfulAiRequestCount = g.Count(x => x.IsSuccess),
                    FailedAiRequestCount = g.Count(x => !x.IsSuccess),
                    LastAiRequestDate = g.Max(x => x.CreatedDate),
                    LastErrorMessage = g
                        .Where(x => !x.IsSuccess)
                        .OrderByDescending(x => x.CreatedDate)
                        .Select(x => x.ErrorMessage)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var aiByConversationMap = aiByConversation.ToDictionary(x => x.ConversationId, x => x);

            var unansweredItems = messagesByConversation
                .Where(x => !aiByConversationMap.TryGetValue(x.ConversationId, out var aiItem) || aiItem.SuccessfulAiRequestCount == 0)
                .Select(x =>
                {
                    aiByConversationMap.TryGetValue(x.ConversationId, out var aiItem);
                    var lastActivityDate = aiItem is null || x.LastMessageDate >= aiItem.LastAiRequestDate
                        ? x.LastMessageDate
                        : aiItem.LastAiRequestDate;

                    return new UnansweredOperationItem(
                        x.ConversationId,
                        lastActivityDate,
                        x.MessageCount,
                        aiItem?.FailedAiRequestCount ?? 0,
                        aiItem?.LastErrorMessage);
                })
                .OrderByDescending(x => x.LastActivityDate)
                .ToList();

            var totalUnansweredOperationCount = unansweredItems.Count;
            var limitedItems = unansweredItems.Take(limit).ToList();

            return new UnansweredOperationsReportResponse(
                StartDate: rangeStart,
                EndDate: rangeEndExclusive.AddTicks(-1),
                TotalUnansweredOperationCount: totalUnansweredOperationCount,
                Items: limitedItems);
        }

        private static void ValidateDateRange(DateTime startDate, DateTime endDate)
        {
            if (startDate.Date > endDate.Date)
                throw new ArgumentException("Başlangıç tarihi, bitiş tarihinden büyük olamaz.");
        }
    }
}
