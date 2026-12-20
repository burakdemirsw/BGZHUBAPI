using System;
using System.Collections.Generic;
using System.IO;

namespace Inbox.Application.DTOs;

// ══════════════════════════════════════════════════════════════
// Kanal adaptörlerinin ürettiği ortak model. Adaptör kaynağı okur, Mesaj Merkezi tablolarına yazmaz.
// ══════════════════════════════════════════════════════════════

/// <summary>Kaynakta değişen kayıt ve değişme tarihi.</summary>
public sealed record InboxSourceChange(Guid SourceId, DateTime UpdatedDate);

/// <summary>Konuşmanın geldiği hesap.</summary>
public sealed record InboxChannelSnapshot(string ChannelCode, string ExternalAccountId, Guid? CompanyExtensionId, string DisplayName, bool IsActive);

/// <summary>Kişinin kanaldaki hesabı. ExternalUserId kanal içinde tekildir.</summary>
public sealed record InboxContactSnapshot(string ExternalUserId, bool IsVerified, Guid? StorefrontCustomerId = null);

/// <summary>Kaynağın kendi tuttuğu panel durumu (site sohbeti).</summary>
public sealed record InboxPanelState(
    int UnreadCount,
    bool IsMarkedUnread,
    Guid? AssignedUserId,
    bool IsAiPaused,
    bool IsArchived,
    bool IsPinned,
    bool IsMuted,
    bool IsBlocked);

public sealed record InboxMessageSnapshot(Guid Id, byte RoleCode, string Content, DateTime SentDate)
{
    public Guid? SenderUserId { get; init; }
    /// <summary>Site sohbetinde site kartları; doğrudan mesajda ekler (<see cref="InboxMediaPart"/> listesi, camelCase).</summary>
    public string? CardsJson { get; init; }
    /// <summary>Kişinin mesaja tepkisi (emoji).</summary>
    public string? Reaction { get; init; }
    /// <summary>Kişi mesajı gönderdikten sonra düzenledi.</summary>
    public bool IsEdited { get; init; }
    /// <summary>Listede görünen kısa metin; boşsa Content'ten üretilir (yazısı olmayan kart / dosya mesajı için).</summary>
    public string? Preview { get; init; }
    public Guid? ReplyToMessageId { get; init; }
    public byte? DeliveryStatus { get; init; }
    public string? ErrorMessage { get; init; }
    public bool? IsLiked { get; init; }
}

/// <summary>
/// Doğrudan mesajın bir eki; ekran <see cref="Kind"/>'a (<c>InboxCodes.MediaKinds</c>) göre çizer. Url ekin kendisi (fotoğraf,
/// video, ses, dosya, hikâye, paylaşımın görseli), Label ekranda üstte yazan ad ("Reels paylaştı", "Hikâyenize yanıt verdi") ya da
/// notice'te açıklamanın kendisi, Title paylaşımın / dosyanın adı, LinkUrl kanalda açan adres, MediaType Url'nin türü
/// ("image" / "video"; hikâye ve paylaşımda). Ürün kartında (product) Url ürünün görseli, Title adı, Label fiyat yazısı, LinkUrl
/// sitedeki sayfasıdır.
/// </summary>
public sealed record InboxMediaPart(
    string Kind, string? Url = null, string? Label = null, string? Title = null, string? LinkUrl = null, string? MediaType = null);

/// <summary>
/// Kaynak kaydın Mesaj Merkezi'ndeki karşılığı. Messages boş olabilir (telefonunu bırakıp yazmayan site ziyaretçisi): konuşma
/// CreatedDate ile, son mesajı boş listelenir. Listelenmeyecek kayıt için adaptör boş liste değil null döner.
/// </summary>
public sealed record InboxConversationSnapshot(
    Guid Id,
    Guid CompanyId,
    InboxChannelSnapshot Channel,
    byte TypeCode,
    byte StatusCode,
    DateTime CreatedDate,
    IReadOnlyList<InboxMessageSnapshot> Messages)
{
    public string? ExternalThreadId { get; init; }
    public DateTime? ReplyDeadline { get; init; }
    public DateTime? UrgentDate { get; init; }
    public InboxContactSnapshot? Contact { get; init; }
    public string? ContactName { get; init; }
    public string? ContactPhone { get; init; }
    public string? SubjectTitle { get; init; }
    public string? SubjectImageUrl { get; init; }
    public string? SubjectUrl { get; init; }
    public DateTime? ContactReadDate { get; init; }
    /// <summary>Kaynak panel durumunu kendisi tutuyorsa dolu; null ise durum Mesaj Merkezi'nde tutulur.</summary>
    public InboxPanelState? PanelState { get; init; }
}

/// <summary>Temsilcinin göndereceği dosya. Content başa sarılabilir olmalıdır.</summary>
public sealed record InboxOutgoingFile(string FileName, long Length, Stream Content);

/// <summary>
/// Temsilcinin cevabı. ClientMessageId: ekranın ürettiği mesaj kimliği; kanal destekliyorsa aynı kimlikle yeniden gönderilen
/// mesaj ikinci kez yazılmaz.
/// </summary>
public sealed record InboxOutgoingMessage(string Text, Guid? ReplyToMessageId = null, Guid? ClientMessageId = null, InboxOutgoingFile? File = null);

public enum InboxStateChangeKind
{
    Read,
    Unread,
    Assign,
    Archive,
    Pin,
    AiPause,
    Hide,
}

/// <summary>Konuşmanın panel durumundaki tek değişiklik. Value: yeni değer (arşivde / sabit / AI durduruldu / gizli); atamada AssigneeId.</summary>
public sealed record InboxStateChange(InboxStateChangeKind Kind, bool Value = true, Guid? AssigneeId = null);
