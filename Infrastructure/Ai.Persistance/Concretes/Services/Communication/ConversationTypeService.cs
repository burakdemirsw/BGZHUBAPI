using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationType;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class ConversationTypeService : IConversationTypeService
    {
        private readonly IConversationTypeRepository _repository;

        public ConversationTypeService(IConversationTypeRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<ConversationTypeResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x =>
                    x.ConversationTypeCode.ToLower().Contains(searchTerm) ||
                    (x.ConversationTypeDescription != null && x.ConversationTypeDescription.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "code" or "conversationtypecode" => request.SortDescending ? query.OrderByDescending(x => x.ConversationTypeCode) : query.OrderBy(x => x.ConversationTypeCode),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderBy(x => x.ConversationTypeCode)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<ConversationTypeResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationTypeResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationTypeNotFound;

            return MapToResponse(entity);
        }

        public async Task<ConversationTypeResponse> CreateAsync(CreateConversationTypeRequest request)
        {
            var entity = new ConversationType
            {
                Id = Guid.NewGuid(),
                ConversationTypeCode = request.ConversationTypeCode,
                ConversationTypeDescription = request.ConversationTypeDescription,
                IsActive = true,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateConversationTypeRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationTypeNotFound;

            entity.ConversationTypeCode = request.ConversationTypeCode;
            entity.ConversationTypeDescription = request.ConversationTypeDescription;
            entity.IsActive = request.IsActive;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationTypeNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ConversationTypeResponse MapToResponse(ConversationType x)
        {
            return new ConversationTypeResponse(
                x.Id, x.ConversationTypeCode, x.ConversationTypeDescription, x.IsActive,
                x.CreatedDate, x.UpdatedDate);
        }
    }
}
