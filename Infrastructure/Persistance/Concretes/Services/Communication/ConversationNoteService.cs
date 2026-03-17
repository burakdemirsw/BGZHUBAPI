using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.ConversationNote;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ConversationNoteService : IConversationNoteService
    {
        private readonly IConversationNoteRepository _repository;

        public ConversationNoteService(IConversationNoteRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ConversationNoteResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<ConversationNoteResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw AppErrors.ConversationNoteNotFound;

            return MapToResponse(entity);
        }

        public async Task<List<ConversationNoteResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _repository
                .GetWhere(x => x.ConversationId == conversationId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<List<ConversationNoteResponse>> GetByNoteIdAsync(Guid noteId)
        {
            var items = await _repository
                .GetWhere(x => x.NoteId == noteId, tracking: false)
                .ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
        }

        public async Task<ConversationNoteResponse> CreateAsync(CreateConversationNoteRequest request)
        {
            var entity = new ConversationNote
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                NoteId = request.NoteId,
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
                throw AppErrors.ConversationNoteNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ConversationNoteResponse MapToResponse(ConversationNote x)
        {
            return new ConversationNoteResponse(
                x.Id, x.ConversationId, x.NoteId, x.CreatedDate);
        }
    }
}
