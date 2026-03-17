using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.ConversationTag;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ConversationTagService : IConversationTagService
    {
        private readonly IConversationTagRepository _repository;

        public ConversationTagService(IConversationTagRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ConversationTagResponse>> GetAllAsync()
        {
            var items = await _repository.GetAll(tracking: false).ToListAsync();
            return items.Select(x => MapToResponse(x)).ToList();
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
                throw AppErrors.ConversationTagNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static ConversationTagResponse MapToResponse(ConversationTag x)
        {
            return new ConversationTagResponse(
                x.Id, x.ConversationId, x.TagId, x.CreatedDate);
        }
    }
}
