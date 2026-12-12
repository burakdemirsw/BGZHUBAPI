using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI mesaj kayıtlarının servis arayüzü.
    /// </summary>
    public interface IAiService
    {
        Task<PagedResult<AiMessageResponse>> GetPagedMessagesAsync(PaginationRequest request);
        Task<AiMessageResponse> GetMessageByIdAsync(Guid id);
        Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId);
        Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request);
        Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request);
        Task DeleteMessageAsync(Guid id);
    }
}
