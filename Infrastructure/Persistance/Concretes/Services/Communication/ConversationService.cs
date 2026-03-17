using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Customer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ConversationService : IConversationService
    {
        private readonly IConversationRepository _conversationRepository;

        public ConversationService(IConversationRepository conversationRepository)
        {
            _conversationRepository = conversationRepository;
        }

        public async Task<List<ConversationResponse>> GetAllAsync()
        {
            var items = await _conversationRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<ConversationResponse> GetByIdAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            return MapToResponse(conversation);
        }

        public async Task<List<ConversationResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _conversationRepository
                .GetWhere(c => c.UserId == userId, tracking: false)
                .OrderByDescending(c => c.LastMessageDate)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<List<ConversationResponse>> GetUnreadByUserIdAsync(Guid userId)
        {
            var items = await _conversationRepository
                .GetWhere(c => c.UserId == userId && !c.IsRead, tracking: false)
                .OrderByDescending(c => c.LastMessageDate)
                .ToListAsync();
            return items.Select(c => MapToResponse(c)).ToList();
        }

        public async Task<ConversationResponse> CreateAsync(CreateConversationRequest request)
        {
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                SocialMediaAccountId = request.SocialMediaAccountId,
                CustomerId = request.CustomerId,
                UserId = request.UserId,
                PlatformAccountId = request.PlatformAccountId,
                CustomerAccountId = request.CustomerAccountId,
                LastMessageId = null,
                LastMessageDate = DateTime.UtcNow,
                IsRead = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();

            return MapToResponse(conversation);
        }

        public async Task UpdateAsync(Guid id, UpdateConversationRequest request)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.SocialMediaAccountId = request.SocialMediaAccountId;
            conversation.CustomerId = request.CustomerId;
            conversation.UserId = request.UserId;
            conversation.PlatformAccountId = request.PlatformAccountId;
            conversation.CustomerAccountId = request.CustomerAccountId;
            conversation.LastMessageId = request.LastMessageId;
            conversation.LastMessageDate = request.LastMessageDate;
            conversation.IsRead = request.IsRead;
            conversation.IsBlocked = request.IsBlocked;
            conversation.IsArchived = request.IsArchived;
            conversation.IsLocked = request.IsLocked;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            _conversationRepository.Remove(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task MarkAsReadAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsRead = true;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        private static ConversationResponse MapToResponse(Conversation c)
        {
            return new ConversationResponse(
                c.Id, c.SocialMediaAccountId, c.CustomerId, c.UserId,
                c.PlatformAccountId, c.CustomerAccountId, c.LastMessageId,
                c.LastMessageDate, c.IsRead, c.IsBlocked, c.IsArchived, c.IsLocked,
                c.CreatedDate, c.UpdatedDate);
        }
    }
}
