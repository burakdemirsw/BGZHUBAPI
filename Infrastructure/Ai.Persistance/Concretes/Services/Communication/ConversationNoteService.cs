using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationNote;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class ConversationNoteService : IConversationNoteService
    {
        private readonly IConversationNoteRepository _repository;

        public ConversationNoteService(IConversationNoteRepository repository)
        {
            _repository = repository;
        }

        public async Task<PagedResult<ConversationNoteResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _repository.GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .Include(x => x.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.NoteText.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => MapToResponse(x))
                .ToListAsync();

            return PagedResult<ConversationNoteResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationNoteResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.User)
                .FirstOrDefaultAsync();

            if (entity is null)
                throw AppErrors.ConversationNoteNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<ConversationNoteResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _repository
                .GetWhere(x => x.ConversationId == conversationId, tracking: false)
                .Include(x => x.User)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<ConversationNoteResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _repository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .Include(x => x.User)
                .OrderByDescending(x => x.CreatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationNoteResponse> CreateAsync(CreateConversationNoteRequest request)
        {
            var entity = new ConversationNote
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                NoteText = request.NoteText,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, UpdateConversationNoteRequest request)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationNoteNotFound;

            entity.NoteText = request.NoteText;
            entity.UpdatedDate = DateTime.Now;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationNoteNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ConversationNoteResponse MapToResponse(ConversationNote x)
        {
            var userName = x.User != null ? $"{x.User.Name} {x.User.LastName}" : string.Empty;
            return new ConversationNoteResponse(
                x.Id,
                x.ConversationId,
                x.UserId,
                x.CompanyId,
                userName,
                x.NoteText,
                x.CreatedDate,
                x.UpdatedDate);
        }
    }
}
