using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.ConversationFavorite;

namespace Application.Services
{
    /// <summary>
    /// Konuşma favorileri yönetimi için servis arayüzü.
    /// </summary>
    public interface IConversationFavoriteService
    {
        Task<List<ConversationFavoriteResponse>> GetAllAsync();
        Task<ConversationFavoriteResponse> GetByIdAsync(Guid id);
        Task<List<ConversationFavoriteResponse>> GetByUserIdAsync(Guid userId);
        Task<List<ConversationFavoriteResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<ConversationFavoriteResponse> AddFavoriteAsync(AddFavoriteRequest request);
        Task AddFavoritesAsync(AddFavoritesRequest request);
        Task RemoveFavoriteAsync(Guid userId, Guid conversationId);
        Task RemoveAllFavoritesByUserIdAsync(Guid userId);
        Task RemoveAllFavoritesByConversationIdAsync(Guid conversationId);
        Task<bool> IsFavoriteAsync(Guid userId, Guid conversationId);
    }
}
