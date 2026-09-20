using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationTag;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class ConversationTagService : IConversationTagService
    {
        private readonly IConversationTagRepository _repository;

        public ConversationTagService(IConversationTagRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<ConversationTagResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(ct => ct.CreatedDate) : query.OrderBy(ct => ct.CreatedDate),
                _ => query.OrderByDescending(ct => ct.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<ConversationTagResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationTagResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationTagNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<ConversationTagResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _repository
                .GetWhere(x => x.ConversationId == conversationId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<ConversationTagResponse>> GetByTagIdAsync(Guid tagId)
        {
            var items = await _repository
                .GetWhere(x => x.TagId == tagId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<ConversationTagResponse> CreateAsync(CreateConversationTagRequest request)
        {
            var entity = new ConversationTag
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                TagId = request.TagId,
                CompanyId = request.CompanyId,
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
                throw AppErrors.ConversationTagNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ConversationTagResponse MapToResponse(ConversationTag x)
        {
            return new ConversationTagResponse(
                x.Id, x.ConversationId, x.TagId, x.CompanyId, x.CreatedDate);
        }
    }
}
