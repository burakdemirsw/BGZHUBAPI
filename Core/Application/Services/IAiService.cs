using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Ai;

namespace Application.Services
{
    /// <summary>
    /// AiKnowledge ve AiMessage işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAiService
    {
        // AiKnowledge
        Task<List<AiKnowledgeResponse>> GetAllKnowledgeAsync();
        Task<AiKnowledgeResponse> GetKnowledgeByIdAsync(Guid id);
        Task<List<AiKnowledgeResponse>> GetKnowledgeByAssistantIdAsync(Guid assistantId);
        Task<AiKnowledgeResponse> CreateKnowledgeAsync(CreateAiKnowledgeRequest request);
        Task UpdateKnowledgeAsync(Guid id, UpdateAiKnowledgeRequest request);
        Task DeleteKnowledgeAsync(Guid id);

        // AiMessage
        Task<List<AiMessageResponse>> GetAllMessagesAsync();
        Task<AiMessageResponse> GetMessageByIdAsync(Guid id);
        Task<List<AiMessageResponse>> GetMessagesByUserIdAsync(Guid userId);
        Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId);
        Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request);
        Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request);
        Task DeleteMessageAsync(Guid id);
        Task MarkMessageAsReadAsync(Guid id);
    }
}
