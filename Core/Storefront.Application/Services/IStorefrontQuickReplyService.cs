using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Temsilcinin hızlı yanıtları ("/kargo"). Şirketin ortak listesidir; başka şirketin kaydı bulunamadı (STOREFRONT_059)
/// sayılır.
/// </summary>
public interface IStorefrontQuickReplyService
{
    /// <summary>Şirketin hızlı yanıtları, başlığa göre.</summary>
    Task<List<StorefrontQuickReplyResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Hızlı yanıtı ekler ya da günceller; kısayol şirkette benzersizdir.</summary>
    Task<StorefrontQuickReplyResponse> SaveAsync(Guid userId, SaveStorefrontQuickReplyRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);
}
