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
            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationResponse> GetByIdAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            return MapToResponse(conversation);
        }

        public async Task<List<ConversationResponse>> GetBySocialMediaAccountIdAsync(Guid socialMediaAccountId)
        {
            var items = await _conversationRepository
                .GetWhere(c => c.SocialMediaAccountId == socialMediaAccountId, tracking: false)
                .OrderByDescending(c => c.UpdatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationResponse> CreateAsync(CreateConversationRequest request)
        {
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                SocialMediaAccountId = request.SocialMediaAccountId,
                CustomerId = request.CustomerId,
                CustomerPlatformAccountId = request.CustomerPlatformAccountId,
                CustomerPlatformUsername = request.CustomerPlatformUsername,
                CustomerPlatformName = request.CustomerPlatformName,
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
            conversation.CustomerPlatformAccountId = request.CustomerPlatformAccountId;
            conversation.CustomerPlatformUsername = request.CustomerPlatformUsername;
            conversation.CustomerPlatformName = request.CustomerPlatformName;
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

        public async Task ArchiveAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsArchived = true;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnarchiveAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsArchived = false;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task BlockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = true;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnblockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = false;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        private static ConversationResponse MapToResponse(Conversation c)
        {
            return new ConversationResponse(
                c.Id,
                c.SocialMediaAccountId,
                c.CustomerId,
                c.CustomerPlatformAccountId,
                c.CustomerPlatformUsername,
                c.CustomerPlatformName,
                c.IsBlocked,
                c.IsArchived,
                c.IsLocked,
                c.CreatedDate,
                c.UpdatedDate);
        }
    }
}
