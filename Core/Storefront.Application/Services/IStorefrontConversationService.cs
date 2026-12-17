using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>
/// Panel: Web Sitesi AI Asistanı sohbetlerini listeleme, okuma ve temsilci olarak cevaplama. Şirket her zaman oturumdaki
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

    /// <summary>
    /// Temsilci mesajını kaydeder; ziyaretçi widget'ta görür. Sohbette AI açıksa durdurulur. Engellenen kişiye yazılamaz
    /// (STOREFRONT_047). Aynı ClientMessageId ile yeniden gönderilen mesaj ikinci kez yazılmaz.
    /// </summary>
    Task<SendStorefrontConversationMessageResponse> SendMessageAsync(Guid userId, SendStorefrontConversationMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Temsilcinin gönderdiği fotoğraf, video ya da belge; istekteki metin dosyanın açıklamasıdır (boş olabilir).</summary>
    Task<SendStorefrontConversationMessageResponse> SendFileAsync(Guid userId, SendStorefrontConversationMessageRequest request, StorefrontAttachmentFile file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hazır kartları (ürün, sesli mesaj, iletilen mesajın kartları) temsilci mesajı olarak gönderir. Kartları sunucu üretir;
    /// istekten kart alınmaz.
    /// </summary>
    Task<SendStorefrontConversationMessageResponse> SendCardsAsync(
        Guid userId, SendStorefrontConversationMessageRequest request, IReadOnlyList<StorefrontChatCard> cards, bool isForwarded, CancellationToken cancellationToken = default);

    /// <summary>Temsilci yazıyor: ziyaretçinin sohbet penceresinde birkaç saniye görünür. Kaydedilmez.</summary>
    Task NotifyTypingAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbeti okunmadı işaretler; sohbet yeniden okununca ya da cevap yazılınca kalkar.</summary>
    Task<StorefrontConversationStateResponse> MarkUnreadAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbeti listenin başına sabitler ya da sabitlemeyi kaldırır (şirketteki herkes için).</summary>
    Task<StorefrontConversationStateResponse> SetPinnedAsync(Guid userId, SetStorefrontConversationPinnedRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbeti sessize alır ya da açar: sessizde yeni mesaj için telefon bildirimi gitmez, ses çalmaz.</summary>
    Task<StorefrontConversationStateResponse> SetMutedAsync(Guid userId, SetStorefrontConversationMutedRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Yetkiliye bildirme isteğini sohbete yazmadan kapatır (müşteriyle telefonda görüşüldü vb.). Temsilcinin mesajı ve arşivleme
    /// isteği zaten kapatır.
    /// </summary>
    Task<StorefrontConversationStateResponse> ResolveOperatorRequestAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ziyaretçiyi engeller ya da engeli kaldırır: engelli ziyaretçi sohbete yazamaz. Telefonu biliniyorsa engelli numaralar
    /// listesine yazılır / listeden çıkar ve o telefonla açılan bütün sohbetlere uygulanır (IStorefrontBlockedPhoneService).
    /// </summary>
    Task<StorefrontConversationStateResponse> SetBlockedAsync(Guid userId, SetStorefrontConversationBlockedRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbetin etiketlerini verilen listeyle değiştirir, yeni listeyi döner. Şirkette olmayan etiket STOREFRONT_055.</summary>
    Task<List<Guid>> SetLabelsAsync(Guid userId, SetStorefrontConversationLabelsRequest request, CancellationToken cancellationToken = default);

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
