using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services
{
    public class AiService : IAiService
    {
        private readonly IAiKnowledgeTypeRepository _aiKnowledgeTypeRepository;
        private readonly IAiKnowledgeRepository _aiKnowledgeRepository;
        private readonly IAiMessageService _aiMessageService;

        public AiService(
            IAiKnowledgeTypeRepository aiKnowledgeTypeRepository,
            IAiKnowledgeRepository aiKnowledgeRepository,
            IAiMessageService aiMessageService)
        {
            _aiKnowledgeTypeRepository = aiKnowledgeTypeRepository;
            _aiKnowledgeRepository = aiKnowledgeRepository;
            _aiMessageService = aiMessageService;
        }

        public async Task<List<AiKnowledgeTypeResponse>> GetAllKnowledgeTypesAsync()
        {
            var items = await _aiKnowledgeTypeRepository
                .GetAll(tracking: false)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();

            return items.Select(MapToKnowledgeTypeResponse).ToList();
        }

        public async Task<AiKnowledgeTypeResponse> GetKnowledgeTypeByIdAsync(Guid id)
        {
            var knowledgeType = await _aiKnowledgeTypeRepository.GetByIdAsync(id);
            if (knowledgeType is null)
                throw AppErrors.AiKnowledgeTypeNotFound;

            return MapToKnowledgeTypeResponse(knowledgeType);
        }

        public async Task<AiKnowledgeTypeResponse> CreateKnowledgeTypeAsync(CreateAiKnowledgeTypeRequest request)
        {
            var knowledgeType = new AiKnowledgeType
            {
                Id = Guid.NewGuid(),
                Type = request.Type,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _aiKnowledgeTypeRepository.AddAsync(knowledgeType);
            await _aiKnowledgeTypeRepository.SaveChangesAsync();

            return MapToKnowledgeTypeResponse(knowledgeType);
        }

        public async Task UpdateKnowledgeTypeAsync(Guid id, UpdateAiKnowledgeTypeRequest request)
        {
            var knowledgeType = await _aiKnowledgeTypeRepository.GetByIdAsync(id);
            if (knowledgeType is null)
                throw AppErrors.AiKnowledgeTypeNotFound;

            knowledgeType.Type = request.Type;
            knowledgeType.IsBlocked = request.IsBlocked;
            knowledgeType.UpdatedDate = DateTime.Now;

            _aiKnowledgeTypeRepository.Update(knowledgeType);
            await _aiKnowledgeTypeRepository.SaveChangesAsync();
        }

        public async Task DeleteKnowledgeTypeAsync(Guid id)
        {
            var knowledgeType = await _aiKnowledgeTypeRepository.GetByIdAsync(id);
            if (knowledgeType is null)
                throw AppErrors.AiKnowledgeTypeNotFound;

            _aiKnowledgeTypeRepository.Remove(knowledgeType);
            await _aiKnowledgeTypeRepository.SaveChangesAsync();
        }

        public async Task<PagedResult<AiKnowledgeResponse>> GetPagedKnowledgeAsync(PaginationRequest request)
        {
            var query = _aiKnowledgeRepository
                .GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .Include(x => x.KnowledgeType)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    x.Prop.ToLower().Contains(searchTerm) ||
                    x.Value.ToLower().Contains(searchTerm) ||
                    (x.ShortDescription != null && x.ShortDescription.ToLower().Contains(searchTerm)) ||
                    (x.KnowledgeType != null && x.KnowledgeType.Type.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "prop" => request.SortDescending ? query.OrderByDescending(x => x.Prop) : query.OrderBy(x => x.Prop),
                "value" => request.SortDescending ? query.OrderByDescending(x => x.Value) : query.OrderBy(x => x.Value),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToKnowledgeResponse(x))
                .ToListAsync();

            return PagedResult<AiKnowledgeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<AiKnowledgeResponse> GetKnowledgeByIdAsync(Guid id)
        {
            var knowledge = await _aiKnowledgeRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.KnowledgeType)
                .FirstOrDefaultAsync();

            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            return MapToKnowledgeResponse(knowledge);
        }

        public async Task<List<AiKnowledgeResponse>> GetKnowledgeByAssistantIdAsync(Guid assistantId)
        {
            var items = await _aiKnowledgeRepository
                .GetWhere(x => x.AiAssistantId == assistantId, tracking: false)
                .Include(x => x.KnowledgeType)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();

            return items.Select(MapToKnowledgeResponse).ToList();
        }

        public async Task<List<AiKnowledgeResponse>> GetKnowledgeByCompanyIdAsync(Guid companyId)
        {
            var items = await _aiKnowledgeRepository
                .GetWhere(x => x.CompanyId == companyId, tracking: false)
                .Include(x => x.KnowledgeType)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();

            return items.Select(MapToKnowledgeResponse).ToList();
        }

        public async Task<AiKnowledgeResponse> CreateKnowledgeAsync(CreateAiKnowledgeRequest request)
        {
            var knowledge = new AiKnowledge
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                UserId = request.UserId,
                AiAssistantId = request.AiAssistantId,
                ExtensionId = request.ExtensionId,
                AiKnowledgeTypeId = request.AiKnowledgeTypeId,
                Prop = request.Prop,
                Value = request.Value,
                ShortDescription = request.ShortDescription,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _aiKnowledgeRepository.AddAsync(knowledge);
            await _aiKnowledgeRepository.SaveChangesAsync();

            var created = await _aiKnowledgeRepository
                .GetWhere(x => x.Id == knowledge.Id, tracking: false)
                .Include(x => x.KnowledgeType)
                .FirstOrDefaultAsync();

            return MapToKnowledgeResponse(created ?? knowledge);
        }

        public async Task UpdateKnowledgeAsync(Guid id, UpdateAiKnowledgeRequest request)
        {
            var knowledge = await _aiKnowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            knowledge.CompanyId = request.CompanyId;
            knowledge.UserId = request.UserId;
            knowledge.AiAssistantId = request.AiAssistantId;
            knowledge.ExtensionId = request.ExtensionId;
            knowledge.AiKnowledgeTypeId = request.AiKnowledgeTypeId;
            knowledge.Prop = request.Prop;
            knowledge.Value = request.Value;
            knowledge.ShortDescription = request.ShortDescription;
            knowledge.UpdatedDate = DateTime.Now;

            _aiKnowledgeRepository.Update(knowledge);
            await _aiKnowledgeRepository.SaveChangesAsync();
        }

        public async Task DeleteKnowledgeAsync(Guid id)
        {
            var knowledge = await _aiKnowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            _aiKnowledgeRepository.Remove(knowledge);
            await _aiKnowledgeRepository.SaveChangesAsync();
        }

        public Task<PagedResult<AiMessageResponse>> GetPagedMessagesAsync(PaginationRequest request)
        {
            return _aiMessageService.GetPagedAsync(request);
        }

        public Task<AiMessageResponse> GetMessageByIdAsync(Guid id)
        {
            return _aiMessageService.GetByIdAsync(id);
        }

        public Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId)
        {
            return _aiMessageService.GetByConversationIdAsync(conversationId);
        }

        public Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request)
        {
            return _aiMessageService.CreateAsync(request);
        }

        public Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request)
        {
            return _aiMessageService.UpdateAsync(id, request);
        }

        public Task DeleteMessageAsync(Guid id)
        {
            return _aiMessageService.DeleteAsync(id);
        }

        private static AiKnowledgeTypeResponse MapToKnowledgeTypeResponse(AiKnowledgeType entity)
        {
            return new AiKnowledgeTypeResponse(
                entity.Id,
                entity.Type,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate);
        }

        private static AiKnowledgeResponse MapToKnowledgeResponse(AiKnowledge entity)
        {
            return new AiKnowledgeResponse(
                entity.Id,
                entity.CompanyId,
                entity.UserId,
                entity.AiAssistantId,
                entity.ExtensionId,
                entity.AiKnowledgeTypeId,
                entity.KnowledgeType?.Type,
                entity.Prop,
                entity.Value,
                entity.ShortDescription,
                entity.CreatedDate,
                entity.UpdatedDate);
        }
    }
}
