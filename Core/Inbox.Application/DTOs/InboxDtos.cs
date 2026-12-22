using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Inbox.Application.DTOs;

/// <summary>
/// Konuşma listesinin görünümü: all (tümü), waiting (firmanın cevabını bekleyen), urgent (cevap süresi 24 saat içinde dolacak
/// ya da hedef süresi aşılmış), unread (okunmamış), mine (oturumdaki kullanıcıya atanan), archived, hidden (gizlenenler; yalnız
/// yöneticiye dolu döner). Arşivdeki konuşma yalnız archived, gizlenen konuşma (arşivde olsa da) yalnız hidden görünümündedir.
/// </summary>
public static class InboxViews
{
    public const string All = "all";
    public const string Waiting = "waiting";
    public const string Urgent = "urgent";
    public const string Unread = "unread";
    public const string Mine = "mine";
    public const string Archived = "archived";
    public const string Hidden = "hidden";
}

/// <summary>
/// Kanalın desteklediği işlemler; ekran düğmelerini buna göre gösterir, kanal adına bakmaz.
/// </summary>
/// <param name="IsPublic">Cevabı herkes görür (pazaryeri ürün sorusu).</param>
/// <param name="MinLength">Cevabın en az uzunluğu.</param>
/// <param name="MaxLength">Cevabın en çok uzunluğu.</param>
/// <param name="MaxReplies">Konuşmaya yazılabilecek cevap sayısı; sınır yoksa null.</param>
/// <param name="CanHide">Konuşma listelerden gizlenebilir (yalnız yönetici).</param>
public sealed record InboxChannelCapabilities(
    int MaxLength,
    int MinLength = 1,
    int? MaxReplies = null,
    bool IsPublic = false,
    bool CanSendFiles = false,
    bool CanQuote = false,
    bool CanDeleteMessages = false,
    bool CanDraftWithAi = false,
    bool CanPauseAi = false,
    bool CanSendTyping = false,
    bool HasReadReceipts = false,
    bool CanHide = false);

/// <summary>Hesabın bağlı olduğu platform (Trendyol, Ticimax); eklentisi olmayan hesapta null'dır. Code küçük harftir.</summary>
public sealed record InboxPlatformResponse(string Code, string Name, string? PhotoUrl);

/// <summary>
/// Firmanın mesaj aldığı hesap ve sayıları (arşivdekiler hariç). Type: konuşmalarının türü (question / chat). AccountId:
/// hesabın kaynaktaki kimliği (pazaryerinde eklenti kaydı, sitede sohbet penceresi). Icon: Font Awesome sınıfı.
/// </summary>
public sealed record InboxChannelResponse(
    Guid Id,
    string ChannelCode,
    string DisplayName,
    string Type,
    string AccountId,
    InboxPlatformResponse? Platform,
    string Icon,
    bool IsActive,
    int WaitingCount,
    int UnreadCount,
    InboxChannelCapabilities Capabilities);

/// <summary>
/// Liste isteği. Şirket istekte gelmez, oturumdaki kullanıcıdan çözülür. Search: kişi adı, telefon, ürün, soru numarası ve
/// mesaj metninde arar. Tarihler son mesaj tarihine göredir (Türkiye günü, bitiş günü dahil). Type: yalnız o türün
/// konuşmaları (question: pazaryeri, chat: web sitesi, direct: sosyal medya); boşsa hepsi. Görünüm sayıları da ona göredir.
/// </summary>
public sealed record InboxConversationListRequest(
    int Page = 1,
    int PageSize = 20,
    string? View = null,
    Guid? ChannelId = null,
    string? Search = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? Type = null);

/// <summary>
/// Listedeki konuşma. Type: question / chat. Status: waiting / answered / closed. LastMessageRole: customer / assistant /
/// agent / external. ReplyDeadline: kanalın verdiği son cevap tarihi. IsUrgent: "Acil" görünümüne giriyor.
/// </summary>
public sealed record InboxConversationListItemResponse(
    Guid Id,
    Guid ChannelId,
    string Type,
    string Status,
    string? ContactName,
    string? ContactPhone,
    string? LastMessagePreview,
    string? LastMessageRole,
    DateTime? LastMessageDate,
    DateTime? ReplyDeadline,
    bool IsUrgent,
    string? SubjectTitle,
    string? SubjectImageUrl,
    int UnreadCount,
    bool IsMarkedUnread,
    Guid? AssignedUserId,
    string? AssignedUserName,
    bool IsAiPaused,
    bool IsArchived,
    bool IsPinned,
    bool IsMuted,
    bool IsBlocked,
    bool IsHidden);

/// <summary>Görünümlerin sayıları (seçili kanala göre; aramadan bağımsız). Hidden: yönetici olmayana 0 döner.</summary>
public sealed record InboxViewCountsResponse(int All, int Waiting, int Urgent, int Unread, int Mine, int Archived, int Hidden);

public sealed record InboxConversationListResponse(
    IReadOnlyList<InboxConversationListItemResponse> Items,
    int TotalCount,
    InboxViewCountsResponse Counts);

/// <summary>Tek konuşmayla yapılan işlemler.</summary>
public sealed record InboxConversationIdRequest(Guid Id);

/// <summary>Alıntılanan mesaj; sonradan silindiyse Role ve Text null'dır.</summary>
public sealed record InboxMessageQuote(Guid MessageId, string? Role, string? Text);

/// <summary>
/// Konuşmanın mesajı. IsFailed: kanal mesajı reddetti, nedeni ErrorMessage'dadır. Cards: site sohbetinde site kartları,
/// doğrudan mesajda ekler (<see cref="InboxMediaPart"/> listesi). Reaction: kişinin mesaja tepkisi (emoji). IsEdited: kişi
/// mesajı gönderdikten sonra düzenledi.
/// </summary>
public sealed record InboxMessageResponse(
    Guid Id,
    string Role,
    string Text,
    JsonElement? Cards,
    string? SenderName,
    DateTime SentDate,
    bool IsFailed,
    string? ErrorMessage,
    bool? IsLiked,
    InboxMessageQuote? ReplyTo,
    string? Reaction = null,
    bool IsEdited = false);

/// <summary>Bekleyen AI taslağı. NeedsReview: dikkatle okunmalı, nedeni ReviewReason'dadır.</summary>
public sealed record InboxDraftResponse(string Text, bool NeedsReview, string? ReviewReason);

/// <summary>
/// Yan bilgi satırı. Url: dış adres (ürün sayfası). ImageUrl: satırın küçük görseli.
/// </summary>
public sealed record InboxContextItem(string Label, string? Value, string? Url = null, string? ImageUrl = null);

/// <summary>Yan bilginin bölümü (ürün, müşteri, sepet, sipariş).</summary>
public sealed record InboxContextSection(string Title, string Icon, IReadOnlyList<InboxContextItem> Items);

/// <summary>
/// Konuşmanın kanaldan okunan güncel bilgisi. CanReply false ise nedeni ReplyBlockedReason'dadır. SourcePath: aynı kaydın
/// kanalın kendi ekranındaki adresi. HasAi: kanalın kendi panelinde AI durumu gösterilmeyen konuşmayı (Instagram) bir AI
/// asistanı cevaplıyor; ekran "AI cevaplıyor / AI'ya devret" çubuğunu gösterir (durdurma: <c>ai-paused</c>).
/// </summary>
public sealed record InboxConversationContext(
    bool CanReply,
    string? ReplyBlockedReason,
    bool IsOnline,
    string? StatusText,
    string SourcePath,
    IReadOnlyList<InboxContextSection> Sections,
    InboxDraftResponse? Draft = null,
    bool HasAi = false);

/// <summary>Kişinin başka konuşması.</summary>
public sealed record InboxRelatedConversationResponse(
    Guid Id,
    Guid ChannelId,
    string Type,
    string Status,
    string? LastMessagePreview,
    string? SubjectTitle,
    DateTime? LastMessageDate);

/// <summary>
/// Konuşma detayı. ContactReadDate: müşteri bu tarihe kadarki cevapları gördü (null: bilinmiyor). Related: aynı kişinin başka
/// konuşmaları. CanHide: kullanıcı bu konuşmayı gizleyebilir ve geri getirebilir.
/// </summary>
public sealed record InboxConversationDetailResponse(
    InboxConversationListItemResponse Conversation,
    DateTime CreatedDate,
    DateTime? ContactReadDate,
    InboxConversationContext Context,
    IReadOnlyList<InboxMessageResponse> Messages,
    IReadOnlyList<InboxRelatedConversationResponse> Related,
    bool CanHide);

/// <summary>Temsilci cevabı. ClientMessageId: aynı değerle yeniden gönderilen mesaj ikinci kez yazılmaz (destekleyen kanalda).</summary>
public sealed record SendInboxMessageRequest(Guid Id, string? Text, Guid? ReplyToMessageId = null, Guid? ClientMessageId = null);

public sealed record DeleteInboxMessageRequest(Guid Id, Guid MessageId);

public sealed record SetInboxUnreadRequest(Guid Id, bool IsUnread);

public sealed record SetInboxAiPausedRequest(Guid Id, bool IsAiPaused);

/// <summary>AssigneeId null ise atama kaldırılır.</summary>
public sealed record AssignInboxConversationRequest(Guid Id, Guid? AssigneeId);

public sealed record SetInboxArchivedRequest(Guid Id, bool IsArchived);

public sealed record SetInboxPinnedRequest(Guid Id, bool IsPinned);

public sealed record SetInboxHiddenRequest(Guid Id, bool IsHidden);

/// <summary>Toplu işlemler: archive, unarchive, read, unread, ai_pause, ai_resume, assign (AssigneeId boşsa atama kalkar).</summary>
public static class InboxBulkActions
{
    public const string Archive = "archive";
    public const string Unarchive = "unarchive";
    public const string Read = "read";
    public const string Unread = "unread";
    public const string AiPause = "ai_pause";
    public const string AiResume = "ai_resume";
    public const string Assign = "assign";
}

/// <summary>Seçilen konuşmalara aynı işlem (InboxBulkActions).</summary>
public sealed record InboxBulkActionRequest(IReadOnlyList<Guid>? Ids, string? Action, Guid? AssigneeId = null);

/// <summary>İşlemin uygulandığı ve uygulanamadığı (bulunamayan, kanalı işlemi desteklemeyen) konuşma sayısı.</summary>
public sealed record InboxBulkActionResponse(int UpdatedCount, int FailedCount);

public sealed record InboxAssigneeResponse(Guid Id, string FullName);

/// <summary>Hazır cevap; cevap alanında "/ShortCode" ile önerilir.</summary>
public sealed record InboxQuickReplyResponse(string Title, string ShortCode, string Content);

/// <summary>
/// Ekranın canlı bildirimi (InboxHub, olay "InboxActivity"). Kind: message / state / typing. Type: question / chat;
/// "yazıyor" bildiriminde null'dır.
/// </summary>
public sealed record InboxActivityNotification(Guid ConversationId, string Kind, bool IsFromCustomer = false, bool IsMuted = false, string? Type = null);
