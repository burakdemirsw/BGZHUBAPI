using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.Message;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class MessageService : IMessageService
    {
        private readonly IMessageRepository _messageRepository;

        public MessageService(IMessageRepository messageRepository)
        {
            _messageRepository = messageRepository;
        }

        public async Task<PagedResult<MessageResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _messageRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(m => m.MessageContent != null && m.MessageContent.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(m => m.CreatedDate) : query.OrderBy(m => m.CreatedDate),
                _ => query.OrderByDescending(m => m.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(m => MapToResponse(m))
                .ToListAsync();

            return PagedResult<MessageResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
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
                MessageContent = request.MessageContent,
                File = request.File,
                FileType = request.FileType,
                RenderPayloadJson = request.RenderPayloadJson,
                Source = request.Source,
                IsRead = false,
                IsLiked = request.IsLiked,
                CreatedUserId = request.CreatedUserId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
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
            message.MessageContent = request.MessageContent;
            message.File = request.File;
            message.FileType = request.FileType;
            message.RenderPayloadJson = request.RenderPayloadJson;
            message.Source = request.Source;
            message.IsRead = request.IsRead;
            message.IsLiked = request.IsLiked;
            message.CreatedUserId = request.CreatedUserId;
            message.UpdatedDate = DateTime.Now;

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
            message.UpdatedDate = DateTime.Now;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        private static MessageResponse MapToResponse(Message m)
        {
            return new MessageResponse(
                m.Id,
                m.ConversationId,
                m.MessageContent,
                m.File,
                m.FileType,
                m.RenderPayloadJson,
                m.Source,
                m.IsRead,
                m.IsLiked,
                m.CreatedUserId,
                m.CreatedDate,
                m.UpdatedDate);
        }
    }
}
