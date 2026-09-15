using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Chat;
using Application.DTOs.Common;
using Application.DTOs.Customer;

namespace Application.Services
{
    /// <summary>
    /// Conversation CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IConversationService
    {
        Task<PagedResult<ConversationResponse>> GetPagedAsync(PaginationRequest request);
        Task<ConversationResponse> GetByIdAsync(Guid id);
        Task<List<ConversationResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<ConversationResponse> CreateAsync(CreateConversationRequest request);
        Task<Guid> CreateConversationAsync(Guid companyId, Guid userId, string firstName, string lastName);
        Task UpdateAsync(Guid id, UpdateConversationRequest request);
        Task DeleteAsync(Guid id);
        Task ArchiveAsync(Guid id);
        Task UnarchiveAsync(Guid id);
        Task BlockAsync(Guid id);
        Task UnblockAsync(Guid id);
        Task FavoriteAsync(Guid id);
        Task UnfavoriteAsync(Guid id);
        Task LockAsync(Guid id);
        Task UnlockAsync(Guid id);
        Task EscalateToHumanAsync(Guid id);
        Task UnescalateToHumanAsync(Guid id);

        // Chat UI için metodlar
        Task<ConversationSidebarResponse> GetSidebarCountsAsync(Guid userId);
        Task<ConversationListResponse> GetUserConversationsAsync(Guid userId, GetConversationsRequest request);
        Task<ConversationMessagesResponse> GetConversationMessagesAsync(Guid userId, Guid conversationId);
        Task SetMessageReactionAsync(Guid userId, Guid conversationId, Guid messageId, bool? isLiked, string? reason = null, string? description = null);
    }
}
