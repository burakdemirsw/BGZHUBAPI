using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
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
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
    }
}
