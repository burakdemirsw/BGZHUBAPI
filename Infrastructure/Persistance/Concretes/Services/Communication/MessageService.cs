using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Message;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class MessageService : IMessageService
    {
        private readonly IMessageRepository _messageRepository;

        public MessageService(IMessageRepository messageRepository)
        {
            _messageRepository = messageRepository;
        }

        public async Task<List<MessageResponse>> GetAllAsync()
        {
            var items = await _messageRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<MessageResponse> GetByIdAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.MessageNotFound;

            return MapToResponse(message);
        }

        public async Task<List<MessageResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<MessageResponse>> GetUnreadByConversationIdAsync(Guid conversationId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId && !m.IsRead, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<MessageResponse> CreateAsync(CreateMessageRequest request)
        {
            var message = new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                PlatformMessageId = request.PlatformMessageId,
                MessageContent = request.MessageContent,
                File = request.File,
                FileType = request.FileType,
                StoryUrl = request.StoryUrl,
                Source = request.Source,
                IsRead = false,
                CreatedUserId = request.CreatedUserId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _messageRepository.AddAsync(message);
            await _messageRepository.SaveChangesAsync();

            return MapToResponse(message);
        }

        public async Task UpdateAsync(Guid id, UpdateMessageRequest request)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.MessageNotFound;

            message.ConversationId = request.ConversationId;
            message.PlatformMessageId = request.PlatformMessageId;
            message.MessageContent = request.MessageContent;
            message.File = request.File;
            message.FileType = request.FileType;
            message.StoryUrl = request.StoryUrl;
            message.Source = request.Source;
            message.IsRead = request.IsRead;
            message.CreatedUserId = request.CreatedUserId;
            message.UpdatedDate = DateTime.UtcNow;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.MessageNotFound;

            _messageRepository.Remove(message);
            await _messageRepository.SaveChangesAsync();
        }

        public async Task MarkAsReadAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.MessageNotFound;

            message.IsRead = true;
            message.UpdatedDate = DateTime.UtcNow;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        private static MessageResponse MapToResponse(Message m)
        {
            return new MessageResponse(
                m.Id,
                m.ConversationId,
                m.PlatformMessageId,
                m.MessageContent,
                m.File,
                m.FileType,
                m.StoryUrl,
                m.Source,
                m.IsRead,
                m.CreatedUserId,
                m.CreatedDate,
                m.UpdatedDate);
        }
    }
}
