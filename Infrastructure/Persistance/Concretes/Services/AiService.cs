using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class AiService : IAiService
    {
        private readonly IAiKnowledgeRepository _knowledgeRepository;
        private readonly IAiMessageRepository _messageRepository;

        public AiService(
            IAiKnowledgeRepository knowledgeRepository,
            IAiMessageRepository messageRepository)
        {
            _knowledgeRepository = knowledgeRepository;
            _messageRepository = messageRepository;
        }

        // ══════════════════════════════════════
        //  AI KNOWLEDGE
        // ══════════════════════════════════════

        public async Task<List<AiKnowledgeResponse>> GetAllKnowledgeAsync()
        {
            var items = await _knowledgeRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(k => MapToKnowledgeResponse(k)).ToList();
        }

        public async Task<AiKnowledgeResponse> GetKnowledgeByIdAsync(Guid id)
        {
            var knowledge = await _knowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            return MapToKnowledgeResponse(knowledge);
        }

        public async Task<List<AiKnowledgeResponse>> GetKnowledgeByAssistantIdAsync(Guid assistantId)
        {
            var items = await _knowledgeRepository
                .GetWhere(k => k.AssistantId == assistantId, tracking: false)
                .ToListAsync();
            return items.Select(k => MapToKnowledgeResponse(k)).ToList();
        }

        public async Task<AiKnowledgeResponse> CreateKnowledgeAsync(CreateAiKnowledgeRequest request)
        {
            var knowledge = new AiKnowledge
            {
                Id = Guid.NewGuid(),
                AssistantId = request.AssistantId,
                Prop = request.Prop,
                Value = request.Value,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _knowledgeRepository.AddAsync(knowledge);
            await _knowledgeRepository.SaveChangesAsync();

            return MapToKnowledgeResponse(knowledge);
        }

        public async Task UpdateKnowledgeAsync(Guid id, UpdateAiKnowledgeRequest request)
        {
            var knowledge = await _knowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            knowledge.AssistantId = request.AssistantId;
            knowledge.Prop = request.Prop;
            knowledge.Value = request.Value;
            knowledge.UpdatedDate = DateTime.UtcNow;

            _knowledgeRepository.Update(knowledge);
            await _knowledgeRepository.SaveChangesAsync();
        }

        public async Task DeleteKnowledgeAsync(Guid id)
        {
            var knowledge = await _knowledgeRepository.GetByIdAsync(id);
            if (knowledge is null)
                throw AppErrors.AiKnowledgeNotFound;

            _knowledgeRepository.Remove(knowledge);
            await _knowledgeRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  AI MESSAGE
        // ══════════════════════════════════════

        public async Task<List<AiMessageResponse>> GetAllMessagesAsync()
        {
            var items = await _messageRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(m => MapToMessageResponse(m)).ToList();
        }

        public async Task<AiMessageResponse> GetMessageByIdAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            return MapToMessageResponse(message);
        }

        public async Task<List<AiMessageResponse>> GetMessagesByUserIdAsync(Guid userId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.UserId == userId, tracking: false)
                .OrderByDescending(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(m => MapToMessageResponse(m)).ToList();
        }

        public async Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId)
        {
            var items = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId, tracking: false)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();
            return items.Select(m => MapToMessageResponse(m)).ToList();
        }

        public async Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request)
        {
            var message = new AiMessage
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserId = request.UserId,
                AssistantId = request.AssistantId,
                ConversationId = request.ConversationId,
                Role = request.Role,
                MessageContent = request.MessageContent,
                ToolCallId = request.ToolCallId,
                ToolName = request.ToolName,
                ToolArgs = request.ToolArgs,
                Model = request.Model,
                ResponseId = request.ResponseId,
                InputTokens = request.InputTokens,
                OutputTokens = request.OutputTokens,
                TotalTokens = request.TotalTokens,
                CostUsd = request.CostUsd,
                Source = request.Source,
                IsRead = false,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _messageRepository.AddAsync(message);
            await _messageRepository.SaveChangesAsync();

            return MapToMessageResponse(message);
        }

        public async Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            message.ApplicationId = request.ApplicationId;
            message.UserId = request.UserId;
            message.AssistantId = request.AssistantId;
            message.ConversationId = request.ConversationId;
            message.Role = request.Role;
            message.MessageContent = request.MessageContent;
            message.ToolCallId = request.ToolCallId;
            message.ToolName = request.ToolName;
            message.ToolArgs = request.ToolArgs;
            message.Model = request.Model;
            message.ResponseId = request.ResponseId;
            message.InputTokens = request.InputTokens;
            message.OutputTokens = request.OutputTokens;
            message.TotalTokens = request.TotalTokens;
            message.CostUsd = request.CostUsd;
            message.Source = request.Source;
            message.IsRead = request.IsRead;
            message.IsBlocked = request.IsBlocked;
            message.UpdatedDate = DateTime.UtcNow;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        public async Task DeleteMessageAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            _messageRepository.Remove(message);
            await _messageRepository.SaveChangesAsync();
        }

        public async Task MarkMessageAsReadAsync(Guid id)
        {
            var message = await _messageRepository.GetByIdAsync(id);
            if (message is null)
                throw AppErrors.AiMessageNotFound;

            message.IsRead = true;
            message.UpdatedDate = DateTime.UtcNow;

            _messageRepository.Update(message);
            await _messageRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static AiKnowledgeResponse MapToKnowledgeResponse(AiKnowledge k)
        {
            return new AiKnowledgeResponse(k.Id, k.AssistantId, k.Prop, k.Value, k.CreatedDate, k.UpdatedDate);
        }

        private static AiMessageResponse MapToMessageResponse(AiMessage m)
        {
            return new AiMessageResponse(
                m.Id, m.ApplicationId, m.UserId, m.AssistantId, m.ConversationId,
                m.Role, m.MessageContent, m.ToolCallId, m.ToolName, m.ToolArgs,
                m.Model, m.ResponseId, m.InputTokens, m.OutputTokens, m.TotalTokens,
                m.CostUsd, m.Source, m.IsRead, m.IsBlocked, m.CreatedDate, m.UpdatedDate);
        }
    }
}
