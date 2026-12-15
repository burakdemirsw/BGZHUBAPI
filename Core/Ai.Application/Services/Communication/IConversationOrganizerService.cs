using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services
{
    /// <summary>
    /// Kullanıcının AI Sohbet listesini düzenlemesi: sabitleme ve bölümler. İkisi de kişiye özeldir; firmadaki diğer
    /// kullanıcıların listesini değiştirmez.
    /// </summary>
    public interface IConversationOrganizerService
    {
        /// <summary>Kullanıcının bölümleri, eklendikleri sırayla.</summary>
        Task<List<ConversationSectionResponse>> GetSectionsAsync(Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Bölüm ekler; ad kullanıcının bölümlerinde tekildir.</summary>
        Task<ConversationSectionResponse> CreateSectionAsync(Guid userId, string? name, CancellationToken cancellationToken = default);

        Task<ConversationSectionResponse> RenameSectionAsync(Guid userId, Guid sectionId, string? name, CancellationToken cancellationToken = default);

        /// <summary>Bölümü siler; içindeki sohbetler silinmez, bölümsüz kalır.</summary>
        Task DeleteSectionAsync(Guid userId, Guid sectionId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Sohbeti sabitler ya da sabitlemeyi kaldırır; bölümü değişmez. Sohbet kullanıcının şirketine ait değilse
        /// <c>AppErrors.ConversationNotFound</c> (404).
        /// </summary>
        Task SetPinnedAsync(Guid userId, Guid conversationId, bool isPinned, CancellationToken cancellationToken = default);

        /// <summary>Sohbeti bölüme taşır; bölüm boşsa bölümden çıkarır. Yetki <see cref="SetPinnedAsync"/> ile aynıdır.</summary>
        Task MoveToSectionAsync(Guid userId, Guid conversationId, Guid? sectionId, CancellationToken cancellationToken = default);
    }
}
