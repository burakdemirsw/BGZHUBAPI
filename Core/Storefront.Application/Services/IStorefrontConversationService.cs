using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: E-Ticaret AI Asistanı sohbetlerini listeleme, okuma ve temsilci olarak cevaplama. Şirket her zaman oturumdaki
/// kullanıcıdan çözülür; başka şirketin sohbeti bulunamadı (STOREFRONT_019) sayılır.
/// </summary>
public interface IStorefrontConversationService
{
    /// <summary>Sohbet listesi (son mesaja göre yeniden eskiye) ve sekme sayıları.</summary>
    Task<StorefrontConversationListResponse> GetListAsync(Guid userId, StorefrontConversationListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbetin mesajları, müşterisi, açık sepeti ve siparişleri. Okundu işaretlemez.</summary>
    Task<StorefrontConversationDetailResponse> GetDetailAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Okunmamış ziyaretçi mesajlarını okundu sayar.</summary>
    Task<StorefrontConversationStateResponse> MarkReadAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Temsilci mesajını kaydeder; ziyaretçi widget'ta görür. Sohbette AI açıksa durdurulur.</summary>
    Task<SendStorefrontConversationMessageResponse> SendMessageAsync(Guid userId, SendStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mesajı (kimin yazdığına bakmadan) kalıcı siler: panelde, ziyaretçinin sohbet penceresinde ve AI'nın okuduğu geçmişte
    /// görünmez. Sepet ve sipariş etkilenmez. Sohbette olmayan mesaj bulunamadı (STOREFRONT_025) sayılır.
    /// </summary>
    Task<StorefrontConversationStateResponse> DeleteMessageAsync(Guid userId, DeleteStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbette AI'yı durdurur ya da yeniden açar.</summary>
    Task<StorefrontConversationStateResponse> SetAiPausedAsync(Guid userId, SetStorefrontConversationAiRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbetin atanabileceği kullanıcılar: oturumdaki kullanıcının şirketinin engelli olmayan kullanıcıları.</summary>
    Task<List<StorefrontAssigneeResponse>> GetAssigneesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbeti kullanıcıya atar ya da atamayı kaldırır. Şirkette olmayan / engelli kullanıcı STOREFRONT_041. Atama yalnız
    /// bilgidir: AI'yı durdurmaz, başkasının cevap yazmasını engellemez.
    /// </summary>
    Task<StorefrontConversationStateResponse> AssignAsync(Guid userId, AssignStorefrontConversationRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbeti arşive kaldırır ya da çıkarır. Ziyaretçi yeniden yazınca sohbet arşivden kendiliğinden çıkar.</summary>
    Task<StorefrontConversationStateResponse> SetArchivedAsync(Guid userId, SetStorefrontConversationArchivedRequest request, CancellationToken cancellationToken = default);

    /// <summary>Canlı bildirim grubunun şirketi (StorefrontChatHub bağlanırken); kullanıcı şirketsizse null.</summary>
    Task<Guid?> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
