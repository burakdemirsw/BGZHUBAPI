using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Application.DTOs.Common;
using Application.DTOs.Customer;

namespace Ai.Application.Services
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

        /// <summary>
        /// Token'daki kullanıcının şirketini döner; şirketi yoksa <c>AppErrors.CompanyAccessDenied</c> (403).
        /// AI Sohbet'te şirket istekten alınmaz: AI ve log / kota bu şirket üzerinden çalışır.
        /// </summary>
        Task<Guid> GetUserCompanyIdAsync(Guid userId);

        /// <summary>
        /// Konuşma kullanıcının şirketine aitse şirketi döner; değilse <c>AppErrors.ConversationNotFound</c> (404).
        /// </summary>
        Task<Guid> GetAccessibleConversationCompanyIdAsync(Guid userId, Guid conversationId);
        Task UpdateAsync(Guid id, UpdateConversationRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Sohbeti arşive kaldırır: firmadaki herkesin listesinden çıkar, arşivlenenler listesinde durur, yeniden soru sorulunca
        /// listeye döner. Konuşma kullanıcının şirketine ait değilse <c>AppErrors.ConversationNotFound</c> (404).
        /// </summary>
        Task ArchiveAsync(Guid userId, Guid id);

        /// <summary>
        /// Sohbetin adını değiştirir; ad firmadaki herkeste değişir, boş ad otomatik ada döndürür. Yetki
        /// <see cref="ArchiveAsync"/> ile aynıdır.
        /// </summary>
        Task RenameAsync(Guid userId, Guid id, string? title);

        /// <summary>Sohbeti arşivden çıkarır; yetki <see cref="ArchiveAsync"/> ile aynıdır.</summary>
        Task UnarchiveAsync(Guid userId, Guid id);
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

        /// <summary>
        /// Sohbetin mesajları. Kullanıcının kendi şirketinin sohbeti ya da Sistem Yöneticisi (AI Sohbet Raporları'ndan başka
        /// şirketin sohbetini açar); değilse <c>AppErrors.CompanyAccessDenied</c> (403), sohbet yoksa
        /// <c>AppErrors.ConversationNotFound</c>.
        /// </summary>
        Task<ConversationMessagesResponse> GetConversationMessagesAsync(Guid userId, Guid conversationId);

        /// <summary>
        /// Conversation'a ait mesaj, token, maliyet ve kota istatistiklerini döner.
        /// </summary>
        Task<ConversationStatsResponse> GetConversationStatsAsync(Guid conversationId);

        /// <summary>
        /// Cevaba beğenme / beğenmeme yazar (<paramref name="isLiked"/> boşsa tepki kaldırılır). Gerekçe ve açıklama isteğe
        /// bağlıdır; biri bile doluysa geri bildirim kaydı açılır. Yetki <see cref="GetConversationMessagesAsync"/> ile aynıdır;
        /// mesaj yoksa <c>AppErrors.MessageNotFound</c>.
        /// </summary>
        Task SetMessageReactionAsync(Guid userId, Guid conversationId, Guid messageId, bool? isLiked, string? reason = null, string? description = null);

        /// <summary>
        /// Cevabı kullanıcı ekranda gördü: mesajı okundu işaretler, "Cevabınız hazır" bildirimi gönderilmez.
        /// Konuşma başka şirketinse <c>AppErrors.ConversationNotFound</c>, mesaj yoksa <c>AppErrors.MessageNotFound</c>.
        /// </summary>
        Task MarkMessageSeenAsync(Guid userId, Guid conversationId, Guid messageId);

        /// <summary>
        /// Mesaja ait like/dislike gerekçelerini döner.
        /// </summary>
        Task<List<MessageReactionReasonResponse>> GetMessageReactionReasonsAsync(Guid conversationId, Guid messageId);

        /// <summary>
        /// Conversation'daki tüm mesajlara ait like/dislike gerekçelerini döner.
        /// </summary>
        Task<List<MessageReactionReasonResponse>> GetConversationReactionReasonsAsync(Guid conversationId);

        /// <summary>
        /// Like/dislike gerekçesini siler.
        /// </summary>
        Task DeleteMessageReactionReasonAsync(Guid id);
    }
}
