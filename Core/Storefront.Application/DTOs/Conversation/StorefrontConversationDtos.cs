using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Application.DTOs.Conversation;

/// <summary>
/// Sohbetler listesinin sekmesi: all (tümü), online (sohbet penceresi şu an açık), waiting (ziyaretçi yetkiliye bildirilmesini
/// istedi; ya da AI durduruldu / şirketin AI kredisi bitti ve son mesaj ziyaretçinin: temsilci cevabı bekliyor), unread (okunmamış ziyaretçi mesajı var), ordered (siparişe dönüştü), rated (ziyaretçi puan verdi),
/// disliked (ziyaretçi en az bir cevabı yetersiz buldu), starred (yıldızlı mesajı var), mine (oturumdaki kullanıcıya atanan), archived (arşive kaldırılan).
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
    public const string Starred = "starred";
    public const string Mine = "mine";
    public const string Archived = "archived";
}

/// <summary>
/// Sohbet listesi isteği. Şirket istekte gelmez, oturumdaki kullanıcıdan çözülür. Search: müşteri adı, telefon,
/// e-posta, sipariş no ve mesaj metninde arar. Tarihler son mesaj tarihine göredir (gün dahil). LabelId: yalnız bu etiketli
/// sohbetler. WidgetId: yalnız bu sitenin sohbetleri; sekme ve etiket sayıları da o siteye göre döner. Ids: yalnız bu
/// sohbetler (ortak listede gösterilen satırların ayrıntısı için; sayıları etkilemez).
/// </summary>
public record StorefrontConversationListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Tab = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    Guid? LabelId = null,
    Guid? WidgetId = null,
    IReadOnlyList<Guid>? Ids = null);

/// <summary>
/// Listedeki sohbet satırı. LastMessage alanları: telefonunu bırakıp hiç yazmayan ziyaretçide null (tarihi CreatedDate'tir).
/// Role: son mesajı yazan (visitor / assistant / operator). VisitorReadDate: ziyaretçi bu tarihe
/// kadarki cevapları gördü (null: bilinmiyor). RatingScore: ziyaretçinin verdiği puan (1-5; vermediyse null).
/// DislikedCount: ziyaretçinin yetersiz bulduğu cevap sayısı. AssignedUserName: sohbetin atandığı kullanıcı (atanmadıysa null).
/// IsMarkedUnread: temsilci elle okunmadı işaretledi (UnreadCount 0 olabilir). LabelIds: sohbetin etiketleri.
/// OperatorRequestedDate: ziyaretçi yetkiliye bildirilmesini istedi, henüz cevap yazılmadı (istek yoksa null).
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
    string? AssignedUserName,
    bool IsPinned,
    bool IsMuted,
    bool IsMarkedUnread,
    bool IsBlocked,
    IReadOnlyList<Guid> LabelIds,
    DateTime? OperatorRequestedDate);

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
    int Archived,
    int Starred);

/// <summary>Etiketin sohbet sayısı (arşivdekiler hariç); sohbeti olmayan etiket listede yoktur.</summary>
public record StorefrontChatLabelCountResponse(Guid LabelId, int Count);

/// <summary>RatingAverage: süzülen sohbetlerin ortalama puanı; yalnız rated sekmesinde dolar.</summary>
public record StorefrontConversationListResponse(
    IReadOnlyList<StorefrontConversationListItemResponse> Items,
    int TotalCount,
    StorefrontConversationCountsResponse Counts,
    IReadOnlyList<StorefrontChatLabelCountResponse> LabelCounts,
    double? RatingAverage = null);

/// <summary>Tek sohbetle yapılan işlemler (detay, okundu).</summary>
public record StorefrontConversationIdRequest(Guid Id);

/// <summary>
/// Sohbet mesajı. Role: visitor / assistant / operator; SenderName yalnız temsilci mesajında doludur. Cards: asistanın
/// gösterdiği kartlar ve temsilcinin gönderdiği dosya (widget'taki JSON'un aynısı; yoksa null). ReplyTo: temsilcinin
/// alıntıladığı mesaj (yoksa null). IsLiked: ziyaretçinin AI cevabını değerlendirmesi (true
/// yeterli, false yetersiz; değerlendirmediyse null). SenderUserId: mesajı yazan temsilci (yalnız kendi mesajını düzenleyebilir).
/// OperatorReaction / VisitorReaction: temsilcinin ve ziyaretçinin bıraktığı emoji. DeliveredDate / ReadDate: cevabın
/// ziyaretçiye ulaştığı ve görüldüğü an (tutulmaya başlamadan önceki mesajlarda null).
/// </summary>
public record StorefrontConversationMessageResponse(
    Guid Id,
    string Role,
    string Text,
    JsonElement? Cards,
    string? SenderName,
    DateTime CreatedDate,
    bool? IsLiked,
    StorefrontMessageQuote? ReplyTo = null,
    Guid? SenderUserId = null,
    string? OperatorReaction = null,
    string? VisitorReaction = null,
    DateTime? EditedDate = null,
    bool IsStarred = false,
    bool IsForwarded = false,
    DateTime? DeliveredDate = null,
    DateTime? ReadDate = null);

/// <summary>
/// Sohbette AI'nın, okunmamışın, atamanın, arşivin, sabitlemenin, sessizin ve engelin durumu. OperatorRequestedDate /
/// OperatorRequestReason: ziyaretçinin açık "yetkiliye bildir" isteği ve konusu (yoksa null).
/// </summary>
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
    DateTime? ArchivedDate,
    bool IsPinned,
    bool IsMuted,
    bool IsMarkedUnread,
    bool IsBlocked,
    string? BlockedByName,
    DateTime? BlockedDate,
    DateTime? OperatorRequestedDate,
    string? OperatorRequestReason);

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
/// ziyaretçi bu tarihe kadarki cevapları gördü (null: bilinmiyor). OperatorMessageFooter: temsilcinin mesajının sonuna
/// gönderilirken eklenecek metin (mağazanın mesaj sonu ayarı); eklenmeyecekse null.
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
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<StorefrontConversationMessageResponse> Messages,
    string? OperatorMessageFooter = null);

/// <summary>
/// Temsilcinin panelden yazdığı mesaj; ilk temsilci mesajı sohbette AI'yı durdurur. ReplyToMessageId: alıntıladığı mesaj
/// (aynı sohbetten). ClientMessageId: ekranın ürettiği mesaj kimliği; bağlantı koptuğunda aynı değerle yeniden gönderilen
/// mesaj ikinci kez yazılmaz, ilk kaydı döner.
/// </summary>
public record SendStorefrontConversationMessageRequest(Guid Id, string? Text, Guid? ReplyToMessageId = null, Guid? ClientMessageId = null);

/// <summary>Temsilcinin gönderdiği dosya (controller multipart istekten doldurur). Content başa sarılabilir olmalıdır.</summary>
public record StorefrontAttachmentFile(string FileName, long Length, Stream Content);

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

/// <summary>Sohbeti listenin başına sabitler (IsPinned true) ya da sabitlemeyi kaldırır.</summary>
public record SetStorefrontConversationPinnedRequest(Guid Id, bool IsPinned);

/// <summary>Sohbetin yeni mesaj bildirimlerini susturur (IsMuted true) ya da açar.</summary>
public record SetStorefrontConversationMutedRequest(Guid Id, bool IsMuted);

/// <summary>Ziyaretçiyi engeller (IsBlocked true) ya da engeli kaldırır; aynı telefonla açılan bütün sohbetlere uygulanır.</summary>
public record SetStorefrontConversationBlockedRequest(Guid Id, bool IsBlocked);

/// <summary>Sohbetin etiketlerini verilen listeyle değiştirir (boş liste hepsini kaldırır).</summary>
public record SetStorefrontConversationLabelsRequest(Guid Id, IReadOnlyList<Guid>? LabelIds);

/// <summary>Şirketin sohbet etiketi. IsList: Sohbetler ekranında ayrı görünüm olarak da gösterilir.</summary>
public record StorefrontChatLabelResponse(Guid Id, string Name, bool IsList);

/// <summary>Etiketi ekler (Id boş) ya da günceller.</summary>
public record SaveStorefrontChatLabelRequest(Guid? Id, string? Name, bool IsList = true);

/// <summary>
/// Panelin canlı bildirimi (StorefrontChatHub, olay "StorefrontChatActivity"). Kind: message (Message dolu) / state /
/// seen (ziyaretçi cevapları gördü, VisitorReadDate dolu) / typing (ziyaretçi yazıyor) / message_changed (Message mesajın son
/// hâli) / delivered (temsilcinin mesajları ziyaretçiye ulaştı). IsMuted: sohbet sessizde, panel ses
/// çalmaz.
/// Yalnız sohbetin şirketindeki panel kullanıcılarına gider.
/// </summary>
public record StorefrontChatActivityNotification(
    Guid SessionId,
    string Kind,
    StorefrontConversationMessageResponse? Message,
    DateTime? VisitorReadDate = null,
    bool IsMuted = false);
