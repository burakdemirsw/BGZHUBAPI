using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.DTOs.Common;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class AiService : IAiService
    {
        private readonly IAiKnowledgeTypeRepository _knowledgeTypeRepository;
        private readonly IAiKnowledgeRepository _knowledgeRepository;
        private readonly IAiMessageRepository _messageRepository;

        public AiService(
            IAiKnowledgeTypeRepository knowledgeTypeRepository,
            IAiKnowledgeRepository knowledgeRepository,
            IAiMessageRepository messageRepository)
        {
            _knowledgeTypeRepository = knowledgeTypeRepository;
            _knowledgeRepository = knowledgeRepository;
            _messageRepository = messageRepository;
        }

        // ══════════════════════════════════════
        //  AI KNOWLEDGE TYPE
        // ══════════════════════════════════════

        public async Task<List<AiKnowledgeTypeResponse>> GetAllKnowledgeTypesAsync()
        {
            var items = await _knowledgeTypeRepository
                .GetAll(tracking: false)
                .OrderBy(t => t.Type)
                .ToListAsync();
            return items.Select(MapToKnowledgeTypeResponse).ToList();
        }

        public async Task<AiKnowledgeTypeResponse> GetKnowledgeTypeByIdAsync(Guid id)
        {
            var type = await _knowledgeTypeRepository.GetByIdAsync(id);
            if (type is null)
                throw AppErrors.AiKnowledgeTypeNotFound;
            return MapToKnowledgeTypeResponse(type);
        }

        public async Task<AiKnowledgeTypeResponse> CreateKnowledgeTypeAsync(CreateAiKnowledgeTypeRequest request)
        {
            var type = new AiKnowledgeType
            {
                Id = Guid.NewGuid(),
                Type = request.Type,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _knowledgeTypeRepository.AddAsync(type);
            await _knowledgeTypeRepository.SaveChangesAsync();

            return MapToKnowledgeTypeResponse(type);
        }

        public async Task UpdateKnowledgeTypeAsync(Guid id, UpdateAiKnowledgeTypeRequest request)
        {
            var type = await _knowledgeTypeRepository.GetByIdAsync(id);
            if (type is null)
                throw AppErrors.AiKnowledgeTypeNotFound;

            type.Type = request.Type;
            type.IsBlocked = request.IsBlocked;
            type.UpdatedDate = DateTime.Now;

            _knowledgeTypeRepository.Update(type);
            await _knowledgeTypeRepository.SaveChangesAsync();
        }

        public async Task DeleteKnowledgeTypeAsync(Guid id)
        {
            var type = await _knowledgeTypeRepository.GetByIdAsync(id);
            if (type is null)
                throw AppErrors.AiKnowledgeTypeNotFound;

            _knowledgeTypeRepository.Remove(type);
            await _knowledgeTypeRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  AI KNOWLEDGE
        // ══════════════════════════════════════

        public async Task<PagedResult<AiKnowledgeResponse>> GetPagedKnowledgeAsync(PaginationRequest request)
        {
            var query = _knowledgeRepository.GetAll(tracking: false).AsQueryable();

            query = query.Where(k => k.CompanyId == request.CompanyId);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(k => k.Prop.ToLower().Contains(searchTerm) || k.Value.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "prop" => request.SortDescending ? query.OrderByDescending(k => k.Prop) : query.OrderBy(k => k.Prop),
                "createddate" => request.SortDescending ? query.OrderByDescending(k => k.CreatedDate) : query.OrderBy(k => k.CreatedDate),
                _ => query.OrderByDescending(k => k.CreatedDate)
            };

            var items = await query
                .Include(k => k.IntegrationUser)
                    .ThenInclude(iu => iu!.Integration)
                .Include(k => k.KnowledgeType)
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(k => MapToKnowledgeResponse(k))
                .ToListAsync();

            return PagedResult<AiKnowledgeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiKnowledgeResponse> GetKnowledgeByIdAsync(Guid id)
        {
            var knowledge = await _knowledgeRepository
                .GetWhere(k => k.Id == id, tracking: false)
                .Include(k => k.IntegrationUser)
                    .ThenInclude(iu => iu!.Integration)
                .Include(k => k.KnowledgeType)
                .FirstOrDefaultAsync();

            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            return MapToKnowledgeResponse(knowledge);
        }

        public async Task<List<AiKnowledgeResponse>> GetKnowledgeByAssistantIdAsync(Guid assistantId)
        {
            var items = await _knowledgeRepository
                .GetWhere(k => k.AiAssistantId == assistantId, tracking: false)
                .Include(k => k.IntegrationUser)
                    .ThenInclude(iu => iu!.Integration)
                .Include(k => k.KnowledgeType)
                .ToListAsync();
            return items.Select(k => MapToKnowledgeResponse(k)).ToList();
        }

        public async Task<List<AiKnowledgeResponse>> GetKnowledgeByCompanyIdAsync(Guid companyId)
        {
            var items = await _knowledgeRepository
                .GetWhere(k => k.CompanyId == companyId, tracking: false)
                .Include(k => k.IntegrationUser)
                    .ThenInclude(iu => iu!.Integration)
                .Include(k => k.KnowledgeType)
                .OrderByDescending(k => k.CreatedDate)
                .ToListAsync();
            return items.Select(k => MapToKnowledgeResponse(k)).ToList();
        }

        public async Task<AiKnowledgeResponse> CreateKnowledgeAsync(CreateAiKnowledgeRequest request)
        {
            var knowledge = new AiKnowledge
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                UserId = request.UserId,
                AiAssistantId = request.AiAssistantId,
                IntegrationUserId = request.IntegrationUserId,
                AiKnowledgeTypeId = request.AiKnowledgeTypeId,
                Prop = request.Prop,
                Value = request.Value,
                ShortDescription = request.ShortDescription,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _knowledgeRepository.AddAsync(knowledge);
            await _knowledgeRepository.SaveChangesAsync();

            return MapToKnowledgeResponse(knowledge);
        }

        public async Task UpdateKnowledgeAsync(Guid id, UpdateAiKnowledgeRequest request)
        {
            var knowledge = await _knowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            knowledge.CompanyId = request.CompanyId;
            knowledge.UserId = request.UserId;
            knowledge.AiAssistantId = request.AiAssistantId;
            knowledge.IntegrationUserId = request.IntegrationUserId;
            knowledge.AiKnowledgeTypeId = request.AiKnowledgeTypeId;
            knowledge.Prop = request.Prop;
            knowledge.Value = request.Value;
            knowledge.ShortDescription = request.ShortDescription;
            knowledge.UpdatedDate = DateTime.Now;

            _knowledgeRepository.Update(knowledge);
            await _knowledgeRepository.SaveChangesAsync();
        }

        public async Task DeleteKnowledgeAsync(Guid id)
        {
            var knowledge = await _knowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            _knowledgeRepository.Remove(knowledge);
            await _knowledgeRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  AI MESSAGE
        // ══════════════════════════════════════

        public async Task<PagedResult<AiMessageResponse>> GetPagedMessagesAsync(PaginationRequest request)
        {
            var query = _messageRepository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(m => m.CreatedDate) : query.OrderBy(m => m.CreatedDate),
                _ => query.OrderByDescending(m => m.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(m => MapToMessageResponse(m))
                .ToListAsync();

            return PagedResult<AiMessageResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiMessageResponse> GetMessageByIdAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            return MapToMessageResponse(message);
        }

        public async Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId, tracking: false)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(m => MapToMessageResponse(m)).ToList();
        }

        public async Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request)
        {
            var message = new AiMessage
            {
                Id = Guid.NewGuid(),
                MessageId = request.MessageId,
                AssistantId = request.AssistantId,
                ConversationId = request.ConversationId,
                Role = request.Role,
                ToolName = request.ToolName,
                ToolArgs = request.ToolArgs,
                ResponseId = request.ResponseId,
                InputTokens = request.InputTokens,
                OutputTokens = request.OutputTokens,
                TotalTokens = request.TotalTokens,
                CostUsd = request.CostUsd,
                Source = request.Source,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _messageRepository.AddAsync(message);
            await _messageRepository.SaveChangesAsync();

            return MapToMessageResponse(message);
        }

        public async Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            message.MessageId = request.MessageId;
            message.AssistantId = request.AssistantId;
            message.ConversationId = request.ConversationId;
            message.Role = request.Role;
            message.ToolName = request.ToolName;
            message.ToolArgs = request.ToolArgs;
            message.ResponseId = request.ResponseId;
            message.InputTokens = request.InputTokens;
            message.OutputTokens = request.OutputTokens;
            message.TotalTokens = request.TotalTokens;
            message.CostUsd = request.CostUsd;
            message.Source = request.Source;
            message.UpdatedDate = DateTime.Now;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        public async Task DeleteMessageAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            _messageRepository.Remove(message);
            await _messageRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static AiKnowledgeTypeResponse MapToKnowledgeTypeResponse(AiKnowledgeType t) =>
            new(t.Id, t.Type, t.IsBlocked, t.CreatedDate, t.UpdatedDate);

        private static AiKnowledgeResponse MapToKnowledgeResponse(AiKnowledge k)
        {
            return new AiKnowledgeResponse(
                k.Id,
                k.CompanyId,
                k.UserId,
                k.AiAssistantId,
                k.IntegrationUserId,
                k.IntegrationUser?.Integration?.IntegrationDescription,
                k.AiKnowledgeTypeId,
                k.KnowledgeType?.Type,
                k.Prop,
                k.Value,
                k.ShortDescription,
                k.CreatedDate,
                k.UpdatedDate);
        }

        private static AiMessageResponse MapToMessageResponse(AiMessage m)
        {
            return new AiMessageResponse(
                m.Id, m.MessageId, m.AssistantId, m.ConversationId,
                m.Role, m.MessageText, m.ToolName, m.ToolArgs, m.ResponseId,
                m.InputTokens, m.OutputTokens, m.TotalTokens,
                m.CostUsd, m.Source, m.CreatedDate, m.UpdatedDate);
        }
    }
}
