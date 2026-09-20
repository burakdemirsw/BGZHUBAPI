using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Extension.Application.DTOs.ExtensionRequestLog;
using Extension.Application.Repositories;
using Extension.Application.Services;
using Extension.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services
{
    /// <summary>
    /// Extension dış API çağrı logları. Liste ve rapor sorguları büyük request/response JSON kolonlarını okumaz;
    /// rapor kırılımları SQL tarafında gruplanır.
    /// </summary>
    public class ExtensionRequestLogService : IExtensionRequestLogService
    {
        private const int MaxPageSize = 200;
        private const int MaxLimit = 500;

        private readonly IExtensionRequestLogRepository _repository;

        public ExtensionRequestLogService(IExtensionRequestLogRepository repository)
        {
            _repository = repository;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // LOGS
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<PagedResult<ExtensionRequestLogSummaryResponse>> GetPagedAsync(ExtensionRequestLogPagedRequest request)
        {
            var pageNumber = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

            var query = _repository.GetAll(tracking: false);

            if (request.CompanyId is { } companyId)
                query = query.Where(x => x.CompanyId == companyId);

            if (!string.IsNullOrWhiteSpace(request.ProviderCode))
                query = query.Where(x => x.ProviderCode == request.ProviderCode.Trim());

            if (!string.IsNullOrWhiteSpace(request.ToolName))
                query = query.Where(x => x.ToolName == request.ToolName.Trim());

            if (request.IsSuccess is { } isSuccess)
                query = query.Where(x => x.IsSuccess == isSuccess);

            if (request.ConversationId is { } conversationId)
                query = query.Where(x => x.ConversationId == conversationId);

            if (request.StartDate is { } startDate)
                query = query.Where(x => x.CreatedDate >= startDate);

            if (request.EndDate is { } endDate)
                query = query.Where(x => x.CreatedDate <= endDate);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.Trim();
                query = query.Where(x => x.ToolName.Contains(term) || (x.ErrorMessage != null && x.ErrorMessage.Contains(term)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(x => x.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(ToSummary)
                .ToListAsync();

            return PagedResult<ExtensionRequestLogSummaryResponse>.Create(items, pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task<ExtensionRequestLogResponse> GetByIdAsync(Guid id)
        {
            var log = await _repository
                .GetWhere(x => x.Id == id, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw AppErrors.ExtensionRequestLogNotFound;

            return MapToResponse(log);
        }

        /// <inheritdoc />
        public async Task<List<ExtensionRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            return await _repository
                .GetWhere(x => x.ConversationId == conversationId, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Select(ToSummary)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task<List<ExtensionRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100)
        {
            return await _repository
                .GetWhere(x => x.CompanyId == companyId && !x.IsSuccess, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Take(Math.Clamp(limit, 1, MaxLimit))
                .Select(ToSummary)
                .ToListAsync();
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id)
        {
            var log = await _repository.GetByIdAsync(id)
                ?? throw AppErrors.ExtensionRequestLogNotFound;

            _repository.Remove(log);
            await _repository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // REPORT
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<ExtensionUsageReportResponse> GetUsageReportAsync(ExtensionReportFilterRequest filter)
        {
            var query = BuildReportQuery(filter);

            var byTool = await query
                .GroupBy(x => new { x.ProviderCode, x.ToolName })
                .Select(g => new
                {
                    g.Key.ProviderCode,
                    g.Key.ToolName,
                    RequestCount = g.Count(),
                    FailedCount = g.Count(x => !x.IsSuccess),
                    DurationSum = g.Sum(x => x.DurationMs ?? 0),
                    DurationCount = g.Count(x => x.DurationMs != null),
                    SampleErrorMessage = g.Max(x => x.ErrorMessage)
                })
                .ToListAsync();

            var byDay = await query
                .GroupBy(x => x.CreatedDate.Date)
                .Select(g => new { Date = g.Key, RequestCount = g.Count(), FailedCount = g.Count(x => !x.IsSuccess) })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var usageByTool = byTool
                .Select(t => new ExtensionUsageByToolResponse(
                    t.ProviderCode,
                    t.ToolName,
                    t.RequestCount,
                    t.FailedCount,
                    SuccessRate(t.RequestCount, t.FailedCount),
                    AverageDuration(t.DurationSum, t.DurationCount),
                    t.SampleErrorMessage))
                .OrderByDescending(t => t.RequestCount)
                .ToList();

            // Sağlayıcı kırılımı tool gruplarından toplanır; tabloya ikinci kez gidilmez.
            var usageByProvider = byTool
                .GroupBy(t => t.ProviderCode)
                .Select(g => new ExtensionUsageByProviderResponse(
                    g.Key,
                    g.Sum(t => t.RequestCount),
                    g.Sum(t => t.FailedCount),
                    SuccessRate(g.Sum(t => t.RequestCount), g.Sum(t => t.FailedCount)),
                    AverageDuration(g.Sum(t => t.DurationSum), g.Sum(t => t.DurationCount))))
                .OrderByDescending(p => p.RequestCount)
                .ToList();

            var totalRequests = byTool.Sum(t => t.RequestCount);
            var failedRequests = byTool.Sum(t => t.FailedCount);

            return new ExtensionUsageReportResponse(
                totalRequests,
                totalRequests - failedRequests,
                failedRequests,
                SuccessRate(totalRequests, failedRequests),
                AverageDuration(byTool.Sum(t => t.DurationSum), byTool.Sum(t => t.DurationCount)),
                usageByProvider,
                usageByTool,
                byDay.Select(d => new ExtensionUsageByDayResponse(DateOnly.FromDateTime(d.Date), d.RequestCount, d.FailedCount)).ToList());
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // HELPERS
        // ══════════════════════════════════════════════════════════════════════════════

        private IQueryable<ExtensionRequestLog> BuildReportQuery(ExtensionReportFilterRequest filter)
        {
            var query = _repository.GetAll(tracking: false);

            if (filter.CompanyId is { } companyId)
                query = query.Where(x => x.CompanyId == companyId);

            if (filter.StartDate is { } startDate)
                query = query.Where(x => x.CreatedDate >= startDate);

            if (filter.EndDate is { } endDate)
                query = query.Where(x => x.CreatedDate <= endDate);

            if (!string.IsNullOrWhiteSpace(filter.ProviderCode))
                query = query.Where(x => x.ProviderCode == filter.ProviderCode.Trim());

            return query;
        }

        private static decimal SuccessRate(int requestCount, int failedCount)
            => requestCount > 0 ? Math.Round((decimal)(requestCount - failedCount) / requestCount * 100, 2) : 0;

        private static decimal AverageDuration(long durationSum, int durationCount)
            => durationCount > 0 ? Math.Round((decimal)durationSum / durationCount, 2) : 0;

        // SQL'e çevrilen projeksiyon: request/response JSON kolonları okunmaz.
        private static readonly Expression<Func<ExtensionRequestLog, ExtensionRequestLogSummaryResponse>> ToSummary = x =>
            new ExtensionRequestLogSummaryResponse(
                x.Id,
                x.CompanyId,
                x.UserId,
                x.ConversationId,
                x.ProviderCode,
                x.ToolName,
                x.IsSuccess,
                x.ErrorMessage,
                x.RowCount,
                x.DurationMs,
                x.CreatedDate);

        private static ExtensionRequestLogResponse MapToResponse(ExtensionRequestLog log)
        {
            return new ExtensionRequestLogResponse(
                log.Id,
                log.CompanyId,
                log.UserId,
                log.ConversationId,
                log.ProviderCode,
                log.ToolName,
                log.RequestJson,
                log.ResponseJson,
                log.IsSuccess,
                log.ErrorMessage,
                log.RowCount,
                log.DurationMs,
                log.CreatedDate,
                log.UpdatedDate);
        }
    }
}
