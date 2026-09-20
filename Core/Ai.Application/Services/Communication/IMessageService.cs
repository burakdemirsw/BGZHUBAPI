using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.Message;

namespace Ai.Application.Services
{
    /// <summary>
    /// Message CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IMessageService
    {
        Task<PagedResult<MessageResponse>> GetPagedAsync(PaginationRequest request);
        Task<MessageResponse> GetByIdAsync(Guid id);
        Task<List<MessageResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<MessageResponse>> GetUnreadByConversationIdAsync(Guid conversationId);
        Task<MessageResponse> CreateAsync(CreateMessageRequest request);
        Task UpdateAsync(Guid id, UpdateMessageRequest request);
        Task DeleteAsync(Guid id);
        Task MarkAsReadAsync(Guid id);
    }
}
