using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Sohbet etiketleri. Şirketin ortak listesidir, şirket oturumdaki kullanıcıdan çözülür; başka şirketin etiketi bulunamadı
/// (STOREFRONT_055) sayılır.
/// </summary>
public interface IStorefrontChatLabelService
{
    /// <summary>Şirketin etiketleri, ada göre.</summary>
    Task<List<StorefrontChatLabelResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Etiketi ekler ya da günceller; ad şirkette benzersizdir.</summary>
    Task<StorefrontChatLabelResponse> SaveAsync(Guid userId, SaveStorefrontChatLabelRequest request, CancellationToken cancellationToken = default);

    /// <summary>Etiketi siler; sohbetlerden de kalkar, sohbetler silinmez.</summary>
    Task DeleteAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);
}
