using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services
{
    /// <summary>
    /// AiMessage CRUD işlemleri için servis implementasyonu.
    /// </summary>
    public class AiMessageService : IAiMessageService
    {
        // AiMessages.CreatedDate datetime'dır ve ~3 ms'ye yuvarlanır; 1 ms'lik adım kayıtları aynı zamana düşürür.
        private const int TimestampStepMs = 10;

        private readonly IAiMessageRepository _aiMessageRepository;

        public AiMessageService(IAiMessageRepository aiMessageRepository)
        {
            _aiMessageRepository = aiMessageRepository;
        }

        public async Task<PagedResult<AiMessageResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _aiMessageRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(m => m.Role.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(m => m.CreatedDate) : query.OrderBy(m => m.CreatedDate),
                _ => query.OrderByDescending(m => m.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(m => MapToResponse(m))
                .ToListAsync();

            return PagedResult<AiMessageResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiMessageResponse> GetByIdAsync(Guid id)
        {
            var aiMessage = await _aiMessageRepository.GetByIdAsync(id);
            if (aiMessage is null)
                throw AppErrors.AiMessageNotFound;

            return MapToResponse(aiMessage);
        }

        public async Task<List<AiMessageResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _aiMessageRepository
                .GetWhere(m => m.ConversationId == conversationId, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<AiMessageResponse> CreateAsync(CreateAiMessageRequest request)
        {
            var aiMessage = MapToEntity(request, DateTime.Now);

            await _aiMessageRepository.AddAsync(aiMessage);
            await _aiMessageRepository.SaveChangesAsync();

            return MapToResponse(aiMessage);
        }

        public async Task<List<AiMessageResponse>> CreateRangeAsync(IReadOnlyList<CreateAiMessageRequest> requests)
        {
            if (requests.Count == 0)
                return [];

            // Kronolojik sıra korunsun diye her kayda artan zaman damgası verilir.
            var baseTime = DateTime.Now;
            var entities = requests
                .Select((request, index) => MapToEntity(request, baseTime.AddMilliseconds(index * TimestampStepMs)))
                .ToList();

            await _aiMessageRepository.AddRangeAsync(entities);
            await _aiMessageRepository.SaveChangesAsync();

            return entities.Select(MapToResponse).ToList();
        }

        private static AiMessage MapToEntity(CreateAiMessageRequest request, DateTime timestamp)
        {
            return new AiMessage
            {
                Id = Guid.NewGuid(),
                MessageId = request.MessageId,
                // Asistan kaydı artık kullanılmıyor (model uygulama + şirket bazında); eski kayıtlarda dolu kalır.
                AssistantId = request.AssistantId,
                ConversationId = request.ConversationId,
                Role = request.Role,
                MessageText = request.MessageText ?? "",
                ToolName = request.ToolName,
                ToolArgs = request.ToolArgs,
                ResponseId = request.ResponseId ?? "",
                InputTokens = request.InputTokens ?? 0,
                OutputTokens = request.OutputTokens ?? 0,
                TotalTokens = request.TotalTokens ?? 0,
                CostUsd = request.CostUsd ?? 0,
                Source = request.Source ?? "",
                CreatedDate = timestamp,
                UpdatedDate = timestamp
            };
        }

        public async Task UpdateAsync(Guid id, UpdateAiMessageRequest request)
        {
            var aiMessage = await _aiMessageRepository.GetByIdAsync(id);
            if (aiMessage is null)
                throw AppErrors.AiMessageNotFound;

            aiMessage.MessageId = request.MessageId;
            aiMessage.AssistantId = request.AssistantId;
            aiMessage.ConversationId = request.ConversationId;
            aiMessage.Role = request.Role;
            aiMessage.MessageText = request.MessageText;
            aiMessage.ToolName = request.ToolName;
            aiMessage.ToolArgs = request.ToolArgs;
            aiMessage.ResponseId = request.ResponseId;
            aiMessage.InputTokens = request.InputTokens;
            aiMessage.OutputTokens = request.OutputTokens;
            aiMessage.TotalTokens = request.TotalTokens;
            aiMessage.CostUsd = request.CostUsd;
            aiMessage.Source = request.Source;
            aiMessage.UpdatedDate = DateTime.Now;

            _aiMessageRepository.Update(aiMessage);
            await _aiMessageRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var aiMessage = await _aiMessageRepository.GetByIdAsync(id);
            if (aiMessage is null)
                throw AppErrors.AiMessageNotFound;

            _aiMessageRepository.Remove(aiMessage);
            await _aiMessageRepository.SaveChangesAsync();
        }

        private static AiMessageResponse MapToResponse(AiMessage m)
        {
            return new AiMessageResponse(
                m.Id,
                m.MessageId,
                m.AssistantId,
                m.ConversationId,
                m.Role,
                m.MessageText,
                m.ToolName,
                m.ToolArgs,
                m.ResponseId,
                m.InputTokens,
                m.OutputTokens,
                m.TotalTokens,
                m.CostUsd,
                m.Source,
                m.CreatedDate,
                m.UpdatedDate);
        }
    }
}
