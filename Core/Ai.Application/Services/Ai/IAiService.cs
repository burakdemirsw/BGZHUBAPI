using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;

namespace Ai.Application.Services
{
    /// <summary>
    /// AiKnowledge ve AiMessage işlemleri için birleşik servis arayüzü.
    /// </summary>
    public interface IAiService
    {
        // AiKnowledgeType
        Task<List<AiKnowledgeTypeResponse>> GetAllKnowledgeTypesAsync();
        Task<AiKnowledgeTypeResponse> GetKnowledgeTypeByIdAsync(Guid id);
        Task<AiKnowledgeTypeResponse> CreateKnowledgeTypeAsync(CreateAiKnowledgeTypeRequest request);
        Task UpdateKnowledgeTypeAsync(Guid id, UpdateAiKnowledgeTypeRequest request);
        Task DeleteKnowledgeTypeAsync(Guid id);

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
