using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Customer;

namespace Application.Services
{
    /// <summary>
    /// Conversation CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IConversationService
    {
        Task<List<ConversationResponse>> GetAllAsync();
        Task<ConversationResponse> GetByIdAsync(Guid id);
        Task<List<ConversationResponse>> GetByUserIdAsync(Guid userId);
        Task<List<ConversationResponse>> GetUnreadByUserIdAsync(Guid userId);
        Task<ConversationResponse> CreateAsync(CreateConversationRequest request);
        Task UpdateAsync(Guid id, UpdateConversationRequest request);
        Task DeleteAsync(Guid id);
        Task MarkAsReadAsync(Guid id);
    }
}
