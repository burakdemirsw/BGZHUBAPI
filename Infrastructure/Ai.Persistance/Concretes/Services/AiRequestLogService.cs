using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AI istek logları servisi - OpenAI ve diğer AI servislerine yapılan HTTP isteklerini yönetir.
    /// </summary>
    public class AiRequestLogService : IAiRequestLogService
    {
        private readonly IAiRequestLogRepository _repository;

        public AiRequestLogService(IAiRequestLogRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<AiRequestLogSummaryResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    (x.ErrorMessage != null && x.ErrorMessage.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "issuccess" => request.SortDescending ? query.OrderByDescending(x => x.IsSuccess) : query.OrderBy(x => x.IsSuccess),
                "statuscode" => request.SortDescending ? query.OrderByDescending(x => x.StatusCode) : query.OrderBy(x => x.StatusCode),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return PagedResult<AiRequestLogSummaryResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiRequestLogResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(x => x.Id == id, tracking: false)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.AiRequestLogNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetByCompanyIdAsync(Guid companyId, int limit = 100)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Take(limit)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _repository
                .GetWhere(x => x.ConversationId == conversationId, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<List<AiRequestLogSummaryResponse>> GetFailedLogsAsync(Guid companyId, int limit = 100)
        {
            var items = await _repository
                .GetWhere(x => x.CompanyId == companyId && !x.IsSuccess, tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .Take(limit)
                .Select(x => MapToSummaryResponse(x))
                .ToListAsync();

            return items;
        }

        public async Task<AiRequestLogResponse> CreateAsync(CreateAiRequestLogRequest request)
        {
            var entity = new AiRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                UserId = request.UserId,
                ConversationId = request.ConversationId,
                AssistantId = request.AssistantId,
                Endpoint = request.Endpoint,
                Model = request.Model,
                RequestBody = request.RequestBody,
                ResponseBody = request.ResponseBody,
                StatusCode = request.StatusCode,
                IsSuccess = request.IsSuccess,
                ErrorMessage = request.ErrorMessage,
                InputTokens = request.InputTokens,
                OutputTokens = request.OutputTokens,
                TotalTokens = request.TotalTokens,
                CostUsd = request.CostUsd,
                DurationMs = request.DurationMs,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.AiRequestLogNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static AiRequestLogResponse MapToResponse(AiRequestLog entity) =>
            new(
                entity.Id,
                entity.CompanyId,
                entity.UserId,
                entity.ConversationId,
                entity.AssistantId,
                entity.Endpoint,
                entity.Model,
                entity.RequestBody,
                entity.ResponseBody,
                entity.StatusCode,
                entity.IsSuccess,
                entity.ErrorMessage,
                entity.InputTokens,
                entity.OutputTokens,
                entity.TotalTokens,
                entity.CostUsd,
                entity.DurationMs,
                entity.CreatedDate,
                entity.UpdatedDate);

        private static AiRequestLogSummaryResponse MapToSummaryResponse(AiRequestLog entity) =>
            new(
                entity.Id,
                entity.CompanyId,
                entity.UserId,
                entity.ConversationId,
                entity.AssistantId,
                entity.Model,
                entity.StatusCode,
                entity.IsSuccess,
                entity.ErrorMessage,
                entity.TotalTokens,
                entity.CostUsd,
                entity.DurationMs,
                entity.CreatedDate);

        // ══════════════════════════════════════════════════════════════════════════════
        // RAPOR METODLARI
        // ══════════════════════════════════════════════════════════════════════════════

        public async Task<AiUsageReportResponse> GetUsageReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter);

            var logs = await query.ToListAsync();

            var totalRequests = logs.Count;
            var successfulRequests = logs.Count(x => x.IsSuccess);
            var failedRequests = totalRequests - successfulRequests;
            var successRate = totalRequests > 0 ? Math.Round((decimal)successfulRequests / totalRequests * 100, 2) : 0;

            var totalInputTokens = logs.Sum(x => x.InputTokens ?? 0);
            var totalOutputTokens = logs.Sum(x => x.OutputTokens ?? 0);
            var totalTokens = logs.Sum(x => x.TotalTokens ?? 0);
            var totalCostUsd = logs.Sum(x => x.CostUsd ?? 0);
            var averageDurationMs = totalRequests > 0 ? Math.Round((decimal)logs.Average(x => x.DurationMs ?? 0), 2) : 0;

            var usageByModel = logs
                .Where(x => !string.IsNullOrEmpty(x.Model))
                .GroupBy(x => x.Model!)
                .Select(g => new AiUsageByModelResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0)))
                .OrderByDescending(x => x.RequestCount)
                .ToList();

            var usageByDay = logs
                .GroupBy(x => DateOnly.FromDateTime(x.CreatedDate))
                .Select(g => new AiUsageByDayResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0)))
                .OrderBy(x => x.Date)
                .ToList();

            return new AiUsageReportResponse(
                totalRequests,
                successfulRequests,
                failedRequests,
                successRate,
                totalInputTokens,
                totalOutputTokens,
                totalTokens,
                totalCostUsd,
                averageDurationMs,
                usageByModel,
                usageByDay);
        }

        public async Task<AiErrorReportResponse> GetErrorReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter).Where(x => !x.IsSuccess);

            var errorLogs = await query.ToListAsync();

            var totalErrors = errorLogs.Count;

            var errorsByStatusCode = errorLogs
                .GroupBy(x => x.StatusCode)
                .Select(g => new AiErrorByStatusCodeResponse(
                    g.Key,
                    g.Count(),
                    g.FirstOrDefault()?.ErrorMessage))
                .OrderByDescending(x => x.Count)
                .ToList();

            var recentErrors = errorLogs
                .OrderByDescending(x => x.CreatedDate)
                .Take(50)
                .Select(x => new AiErrorDetailResponse(
                    x.Id,
                    x.ConversationId,
                    x.Model,
                    x.StatusCode,
                    x.ErrorMessage,
                    x.CreatedDate))
                .ToList();

            return new AiErrorReportResponse(totalErrors, errorsByStatusCode, recentErrors);
        }

        public async Task<AiCostReportResponse> GetCostReportAsync(AiReportFilterRequest filter)
        {
            var query = BuildFilteredQuery(filter);

            var logs = await query.ToListAsync();

            var totalCostUsd = logs.Sum(x => x.CostUsd ?? 0);
            var totalRequests = logs.Count;
            var totalTokens = logs.Sum(x => x.TotalTokens ?? 0);

            var averageCostPerRequest = totalRequests > 0 ? Math.Round(totalCostUsd / totalRequests, 6) : 0;
            var averageCostPerThousandTokens = totalTokens > 0 ? Math.Round(totalCostUsd / totalTokens * 1000, 6) : 0;

            var costByModel = logs
                .Where(x => !string.IsNullOrEmpty(x.Model))
                .GroupBy(x => x.Model!)
                .Select(g =>
                {
                    var modelTokens = g.Sum(x => x.TotalTokens ?? 0);
                    var modelCost = g.Sum(x => x.CostUsd ?? 0);
                    return new AiCostByModelResponse(
                        g.Key,
                        g.Count(),
                        modelTokens,
                        modelCost,
                        modelTokens > 0 ? Math.Round(modelCost / modelTokens * 1000, 6) : 0);
                })
                .OrderByDescending(x => x.TotalCostUsd)
                .ToList();

            var costByDay = logs
                .GroupBy(x => DateOnly.FromDateTime(x.CreatedDate))
                .Select(g => new AiCostByDayResponse(
                    g.Key,
                    g.Count(),
                    g.Sum(x => x.TotalTokens ?? 0),
                    g.Sum(x => x.CostUsd ?? 0)))
                .OrderBy(x => x.Date)
                .ToList();

            return new AiCostReportResponse(
                totalCostUsd,
                averageCostPerRequest,
                averageCostPerThousandTokens,
                costByModel,
                costByDay);
        }

        private IQueryable<AiRequestLog> BuildFilteredQuery(AiReportFilterRequest filter)
        {
            var query = _repository.GetAll(tracking: false);

            if (filter.CompanyId.HasValue)
                query = query.Where(x => x.CompanyId == filter.CompanyId.Value);

            if (filter.StartDate.HasValue)
                query = query.Where(x => x.CreatedDate >= filter.StartDate.Value);

            if (filter.EndDate.HasValue)
                query = query.Where(x => x.CreatedDate <= filter.EndDate.Value);

            if (!string.IsNullOrWhiteSpace(filter.Model))
                query = query.Where(x => x.Model == filter.Model);

            return query;
        }
    }
}
