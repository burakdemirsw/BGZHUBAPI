using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Storefront.Application.DTOs.Conversation;

/// <summary>
/// Sohbetler listesinin sekmesi: all (tümü), online (sohbet penceresi şu an açık), waiting (AI durduruldu, son mesaj
/// ziyaretçinin: temsilci cevabı bekliyor), unread (okunmamış ziyaretçi mesajı var), ordered (siparişe dönüştü), rated (ziyaretçi puan verdi),
/// disliked (ziyaretçi en az bir cevabı yetersiz buldu), mine (oturumdaki kullanıcıya atanan), archived (arşive kaldırılan).
/// Arşivdeki sohbet yalnız archived sekmesinde listelenir ve sayılır.
/// </summary>
public static class StorefrontConversationTabs
{
    public const string All = "all";
    public const string Online = "online";
    public const string Waiting = "waiting";
    public const string Unread = "unread";
    public const string Ordered = "ordered";
    public const string Rated = "rated";
    public const string Disliked = "disliked";
    public const string Mine = "mine";
    public const string Archived = "archived";
}

/// <summary>
/// Sohbet listesi isteği. Şirket istekte gelmez, oturumdaki kullanıcıdan çözülür. Search: müşteri adı, telefon,
/// e-posta, sipariş no ve mesaj metninde arar. Tarihler son mesaj tarihine göredir (gün dahil).
/// </summary>
public record StorefrontConversationListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Tab = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Listedeki sohbet satırı. Role: son mesajı yazan (visitor / assistant / operator). VisitorReadDate: ziyaretçi bu tarihe
/// kadarki cevapları gördü (null: bilinmiyor). RatingScore: ziyaretçinin verdiği puan (1-5; vermediyse null).
/// DislikedCount: ziyaretçinin yetersiz bulduğu cevap sayısı. AssignedUserName: sohbetin atandığı kullanıcı (atanmadıysa null).
/// </summary>
public record StorefrontConversationListItemResponse(
    Guid Id,
    string? CustomerName,
    string? CustomerPhone,
    string? LastMessagePreview,
    string? LastMessageRole,
    DateTime? LastMessageDate,
    DateTime CreatedDate,
    int MessageCount,
    int UnreadCount,
    bool IsAiPaused,
    bool IsOnline,
    bool HasOpenCart,
    string? OrderStatus,
    string? OrderNumber,
    string? Origin,
    DateTime? VisitorReadDate,
    int? RatingScore,
    int DislikedCount,
    string? AssignedUserName);

/// <summary>Sekmelerin sayıları (arama ve tarihten bağımsız, şirketin bütün sohbetleri).</summary>
public record StorefrontConversationCountsResponse(
    int All,
    int Online,
    int Waiting,
    int Unread,
    int Ordered,
    int Rated,
    int Disliked,
    int Mine,
    int Archived);

/// <summary>RatingAverage: süzülen sohbetlerin ortalama puanı; yalnız rated sekmesinde dolar.</summary>
public record StorefrontConversationListResponse(
    IReadOnlyList<StorefrontConversationListItemResponse> Items,
    int TotalCount,
    StorefrontConversationCountsResponse Counts,
    double? RatingAverage = null);

/// <summary>Tek sohbetle yapılan işlemler (detay, okundu).</summary>
public record StorefrontConversationIdRequest(Guid Id);

/// <summary>
/// Sohbet mesajı. Role: visitor / assistant / operator; SenderName yalnız temsilci mesajında doludur. Cards: asistanın
/// gösterdiği kartlar (widget'taki JSON'un aynısı; yoksa null). IsLiked: ziyaretçinin AI cevabını değerlendirmesi (true
/// yeterli, false yetersiz; değerlendirmediyse null).
/// </summary>
public record StorefrontConversationMessageResponse(
    Guid Id,
    string Role,
    string Text,
    JsonElement? Cards,
    string? SenderName,
    DateTime CreatedDate,
    bool? IsLiked);

/// <summary>Sohbette AI'nın, okunmamışın, atamanın ve arşivin durumu.</summary>
public record StorefrontConversationStateResponse(
    Guid Id,
    bool IsAiPaused,
    string? AiPausedByName,
    DateTime? AiPausedDate,
    int UnreadCount,
    Guid? AssignedUserId,
    string? AssignedUserName,
    string? AssignedByName,
    DateTime? AssignedDate,
    bool IsArchived,
    string? ArchivedByName,
    DateTime? ArchivedDate);

/// <summary>
/// Sohbetin müşterisi (sohbette sipariş bilgisi girildiyse; girilmediyse yalnız sohbet başındaki telefon dolu).
/// IsPhoneVerified: telefon SMS koduyla doğrulandı.
/// </summary>
public record StorefrontConversationCustomerResponse(
    string? FullName,
    string? Phone,
    string? Email,
    bool IsPhoneVerified);

public record StorefrontConversationCartLineResponse(
    string ProductName,
    string? VariantLabel,
    string? ImageUrl,
    string? ProductUrl,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>Sohbetin açık sepeti; boşsa ya da yoksa null döner.</summary>
public record StorefrontConversationCartResponse(
    IReadOnlyList<StorefrontConversationCartLineResponse> Lines,
    int ItemCount,
    decimal Total,
    string CurrencyCode);

/// <summary>Sohbetten verilen sipariş. Status: sending (sonuç bekleniyor) / sent / failed.</summary>
public record StorefrontConversationOrderResponse(
    string Status,
    string? OrderNumber,
    decimal GrandTotal,
    string CurrencyCode,
    string? PaymentMethodName,
    string? ErrorMessage,
    DateTime CreatedDate);

/// <summary>Ziyaretçinin sohbete verdiği puan (1-5) ve isteğe bağlı yorumu.</summary>
public record StorefrontConversationRatingResponse(
    int Score,
    string? Comment,
    DateTime RatedDate);

/// <summary>
/// Sohbet detayı. IsExpired: oturumun süresi doldu, ziyaretçi yeni mesajı göremez (cevap yazılamaz). VisitorReadDate:
/// ziyaretçi bu tarihe kadarki cevapları gördü (null: bilinmiyor).
/// </summary>
public record StorefrontConversationDetailResponse(
    Guid Id,
    DateTime CreatedDate,
    DateTime? LastSeenDate,
    DateTime? VisitorReadDate,
    bool IsOnline,
    bool IsExpired,
    string? Origin,
    StorefrontConversationStateResponse State,
    StorefrontConversationCustomerResponse? Customer,
    StorefrontConversationCartResponse? Cart,
    IReadOnlyList<StorefrontConversationOrderResponse> Orders,
    StorefrontConversationRatingResponse? Rating,
    IReadOnlyList<StorefrontConversationMessageResponse> Messages);

/// <summary>Temsilcinin panelden yazdığı mesaj; ilk temsilci mesajı sohbette AI'yı durdurur.</summary>
public record SendStorefrontConversationMessageRequest(Guid Id, string Text);

public record SendStorefrontConversationMessageResponse(
    StorefrontConversationMessageResponse Message,
    StorefrontConversationStateResponse State);

/// <summary>Sohbetten tek mesajı siler (Id sohbet, MessageId mesaj). Geri alınamaz.</summary>
public record DeleteStorefrontConversationMessageRequest(Guid Id, Guid MessageId);

/// <summary>AI'yı sohbette durdurur (IsAiPaused true) ya da yeniden açar ("AI'ya devret").</summary>
public record SetStorefrontConversationAiRequest(Guid Id, bool IsAiPaused);

/// <summary>Sohbetin atanabileceği kullanıcı.</summary>
public record StorefrontAssigneeResponse(Guid Id, string FullName);

/// <summary>Sohbeti kullanıcıya atar; AssigneeId null ise atamayı kaldırır.</summary>
public record AssignStorefrontConversationRequest(Guid Id, Guid? AssigneeId);

/// <summary>Sohbeti arşive kaldırır (IsArchived true) ya da arşivden çıkarır.</summary>
public record SetStorefrontConversationArchivedRequest(Guid Id, bool IsArchived);

/// <summary>
/// Panelin canlı bildirimi (StorefrontChatHub, olay "StorefrontChatActivity"). Kind: message (Message dolu) / state /
/// seen (ziyaretçi cevapları gördü, VisitorReadDate dolu).
/// Yalnız sohbetin şirketindeki panel kullanıcılarına gider.
/// </summary>
public record StorefrontChatActivityNotification(
    Guid SessionId,
    string Kind,
    StorefrontConversationMessageResponse? Message,
    DateTime? VisitorReadDate = null);
