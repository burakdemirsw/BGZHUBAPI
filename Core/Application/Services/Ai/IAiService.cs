using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.DTOs.Common;

namespace Application.Services
{
    /// <summary>
    /// AiKnowledge ve AiMessage işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAiService
    {
        // AiKnowledge
        Task<PagedResult<AiKnowledgeResponse>> GetPagedKnowledgeAsync(PaginationRequest request);
        Task<AiKnowledgeResponse> GetKnowledgeByIdAsync(Guid id);
        Task<List<AiKnowledgeResponse>> GetKnowledgeByAssistantIdAsync(Guid assistantId);
        Task<List<AiKnowledgeResponse>> GetKnowledgeByCompanyIdAsync(Guid companyId);
        Task<AiKnowledgeResponse> CreateKnowledgeAsync(CreateAiKnowledgeRequest request);
        Task UpdateKnowledgeAsync(Guid id, UpdateAiKnowledgeRequest request);
        Task DeleteKnowledgeAsync(Guid id);

        // AiMessage
        Task<PagedResult<AiMessageResponse>> GetPagedMessagesAsync(PaginationRequest request);
        Task<AiMessageResponse> GetMessageByIdAsync(Guid id);
        Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId);
        Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request);
        Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request);
        Task DeleteMessageAsync(Guid id);
    }
}
