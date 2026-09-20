using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationListDescription;
using Ai.Application.DTOs.ConversationList;

namespace Ai.Application.Services
{
    /// <summary>
    /// Konuşma listesi yönetimi için servis arayüzü.
    /// </summary>
    public interface IConversationListService
    {
        // Liste tanımları (ConversationListDescription)
        Task<PagedResult<ConversationListDescriptionResponse>> GetListDescriptionsPagedAsync(PaginationRequest request);
        Task<ConversationListDescriptionResponse> GetListDescriptionByIdAsync(Guid id);
        Task<List<ConversationListDescriptionResponse>> GetListDescriptionsByUserIdAsync(Guid userId);
        Task<ConversationListDescriptionResponse> CreateListDescriptionAsync(CreateConversationListDescriptionRequest request);
        Task UpdateListDescriptionAsync(Guid id, UpdateConversationListDescriptionRequest request);
        Task DeleteListDescriptionAsync(Guid id);

        // Konuşma-Liste ilişkileri (ConversationList)
        Task<List<ConversationListResponse>> GetConversationsByListIdAsync(Guid listId);
        Task<List<ConversationListResponse>> GetListsByConversationIdAsync(Guid conversationId);
        Task<ConversationListResponse> AddConversationToListAsync(AddConversationToListRequest request);
        Task AddConversationsToListAsync(AddConversationsToListRequest request);
        Task RemoveConversationFromListAsync(Guid conversationId, Guid listId);
        Task RemoveAllConversationsFromListAsync(Guid listId);
        Task RemoveAllListsFromConversationAsync(Guid conversationId);
    }
}
