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
            return items.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<MessageResponse> GetByIdAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.MessageNotFound;

            return MapToResponse(message);
        }

        public async Task<List<MessageResponse>> GetByApplicationIdAsync(Guid IntegrationId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<List<MessageResponse>> GetByAssignedUserIdAsync(Guid assignedUserId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.AssignedUserId == assignedUserId, tracking: false)
                .ToListAsync();
            return items.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<List<MessageResponse>> GetByFromIdAsync(string fromId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.FromId == fromId, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<List<MessageResponse>> GetUnreadMessagesByFromIdAsync(string fromId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.FromId == fromId && !m.IsRead, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(m => MapToResponse(m)).ToList();
        }

        public async Task<MessageResponse> CreateAsync(CreateMessageRequest request)
        {
            var message = new Message
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                AssignedUserId = request.AssignedUserId,
                ReplyUserId = request.ReplyUserId,
                SocialMediaId = request.SocialMediaId,
                MessageId = request.MessageId,
                ConversationId = request.ConversationId,
                ThreadId = request.ThreadId,
                MessageContent = request.MessageContent,
                FromId = request.FromId,
                FromUsername = request.FromUsername,
                FromName = request.FromName,
                ToId = request.ToId,
                ToName = request.ToName,
                File = request.File,
                FileType = request.FileType,
                StoryUrl = request.StoryUrl,
                MessageType = request.MessageType,
                IsRead = false,
                IsBlocked = false,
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

            message.IntegrationId = request.IntegrationId;
            message.AssignedUserId = request.AssignedUserId;
            message.ReplyUserId = request.ReplyUserId;
            message.SocialMediaId = request.SocialMediaId;
            message.MessageId = request.MessageId;
            message.ConversationId = request.ConversationId;
            message.ThreadId = request.ThreadId;
            message.MessageContent = request.MessageContent;
            message.FromId = request.FromId;
            message.FromUsername = request.FromUsername;
            message.FromName = request.FromName;
            message.ToId = request.ToId;
            message.ToName = request.ToName;
            message.File = request.File;
            message.FileType = request.FileType;
            message.StoryUrl = request.StoryUrl;
            message.MessageType = request.MessageType;
            message.IsRead = request.IsRead;
            message.IsBlocked = request.IsBlocked;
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
                m.Id, m.IntegrationId, m.AssignedUserId, m.ReplyUserId,
                m.SocialMediaId, m.MessageId, m.ConversationId, m.ThreadId,
                m.MessageContent, m.FromId, m.FromUsername, m.FromName,
                m.ToId, m.ToName, m.File, m.FileType, m.StoryUrl,
                m.MessageType, m.IsRead, m.IsBlocked, m.CreatedDate, m.UpdatedDate);
        }
    }
}
