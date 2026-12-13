using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Sohbetin panel özeti (son mesaj, okunmamış, çevrimiçi) ve mesajın ekrana dönüşümü. Widget uçları ile panel uçları aynı
/// kuralları kullanır.
/// </summary>
internal static partial class StorefrontConversationRules
{
    public const int PreviewMaxLength = 200;

    /// <summary>Ziyaretçinin sohbete verebileceği puan aralığı ve yorumunun en fazla uzunluğu.</summary>
    public const int MinRatingScore = 1;
    public const int MaxRatingScore = 5;
    public const int MaxRatingCommentLength = 500;

    /// <summary>Fotoğraf kartının CardsJson'daki izi (kartlar camelCase ve boşluksuz yazılır).</summary>
    public const string PhotoCardMarker = "\"type\":\"" + StorefrontCodes.CardTypes.Photo + "\"";

    private const string AttachmentCardMarker = "\"type\":\"" + StorefrontCodes.CardTypes.Attachment + "\"";

    /// <summary>
    /// Widget'ın son isteğinden bu kadar saniye geçmediyse ziyaretçi "çevrimiçi" sayılır. Widget açıkken 5, kapalıyken
    /// 20 sn'de bir yoklar; son görülme en sık 30 sn'de bir yazılır.
    /// </summary>
    public const int OnlineWindowSeconds = 90;

    private static readonly TimeSpan LastSeenWriteInterval = TimeSpan.FromSeconds(30);

    public static string RoleName(byte roleCode) => roleCode switch
    {
        StorefrontCodes.MessageRoles.Assistant => "assistant",
        StorefrontCodes.MessageRoles.Operator => "operator",
        _ => "visitor",
    };

    public static string OrderStatusName(byte statusCode) => statusCode switch
    {
        StorefrontCodes.OrderStatuses.Sent => "sent",
        StorefrontCodes.OrderStatuses.Failed => "failed",
        _ => "sending",
    };

    /// <summary>
    /// Yeni mesajı oturumun özetine işler: son mesaj ve (ziyaretçi yazdıysa) okunmamış sayısı. Ziyaretçi yazdıysa ya da
    /// yaptığı işleme asistan cevap verdiyse arşivdeki sohbet listeye döner; temsilcinin mesajı arşivden çıkarmaz.
    /// </summary>
    public static void ApplyMessage(StorefrontChatSession session, StorefrontChatMessage message)
    {
        SetLastMessage(session, message);
        if (message.RoleCode == StorefrontCodes.MessageRoles.Visitor)
            session.UnreadCount++;
        if (session.IsArchived && message.RoleCode != StorefrontCodes.MessageRoles.Operator)
            SetArchived(session, archivedByUserId: null, message.CreatedDate);
    }

    /// <summary>Sohbeti arşive kaldırır; archivedByUserId null ise arşivden çıkarır.</summary>
    public static void SetArchived(StorefrontChatSession session, Guid? archivedByUserId, DateTime now)
    {
        session.IsArchived = archivedByUserId is not null;
        session.ArchivedByUserId = archivedByUserId;
        session.ArchivedDate = archivedByUserId is null ? null : now;
    }

    /// <summary>Oturumun son mesaj özetini yazar; mesaj kalmadıysa (hepsi silindi) boşalır ve sohbet listelenmez.</summary>
    public static void SetLastMessage(StorefrontChatSession session, StorefrontChatMessage? message)
    {
        session.LastMessageDate = message?.CreatedDate;
        session.LastMessagePreview = message is null ? null : Preview(message.Content, message.CardsJson);
        session.LastMessageRoleCode = message?.RoleCode;
    }

    /// <summary>Son görülme her yoklamada değil, aralıkla yazılır (veritabanına gereksiz yazma olmasın).</summary>
    public static bool ShouldWriteLastSeen(DateTime? lastSeenDate, DateTime now)
        => lastSeenDate is not { } seen || now - seen >= LastSeenWriteInterval;

    /// <summary>
    /// Ziyaretçinin gördüğü son cevabın tarihini ileri alır; ilerlediyse true. Tarih tarayıcıdan gelir: geri alınmaz ve
    /// şimdiden ileri olamaz (henüz yazılmamış mesaj görülmüş sayılmasın).
    /// </summary>
    public static bool AdvanceVisitorRead(StorefrontChatSession session, DateTime? readUntil, DateTime now)
    {
        if (readUntil is not { } value)
            return false;

        var read = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
        if (read > now)
            read = now;
        if (session.VisitorReadDate is { } current && read <= current)
            return false;

        session.VisitorReadDate = read;
        return true;
    }

    public static bool IsOnline(DateTime? lastSeenDate, DateTime now)
        => lastSeenDate is { } seen && now - seen <= TimeSpan.FromSeconds(OnlineWindowSeconds);

    /// <summary>Listede görünen tek satırlık metin; metni olmayan kart mesajı için kısa açıklama.</summary>
    public static string Preview(string? content, string? cardsJson)
    {
        var text = Whitespace().Replace(content ?? string.Empty, " ").Trim();
        if (text.Length == 0)
        {
            if (string.IsNullOrWhiteSpace(cardsJson))
                return string.Empty;
            if (cardsJson.Contains(AttachmentCardMarker, StringComparison.Ordinal))
                text = AttachmentPreview(cardsJson);
            else
                return cardsJson.Contains(PhotoCardMarker, StringComparison.Ordinal) ? "Fotoğraf" : "Kart gönderildi";
        }
        return text.Length <= PreviewMaxLength ? text : text[..(PreviewMaxLength - 1)] + "…";
    }

    /// <summary>Temsilcinin gönderdiği dosyanın kısa adı: "Fotoğraf", "Video" ya da "Belge: fatura.pdf".</summary>
    private static string AttachmentPreview(string cardsJson)
    {
        using var document = JsonDocument.Parse(cardsJson);
        foreach (var card in document.RootElement.EnumerateArray())
        {
            if (!card.TryGetProperty("kind", out var kind))
                continue;
            return kind.GetString() switch
            {
                StorefrontCodes.AttachmentKinds.Image => "Fotoğraf",
                StorefrontCodes.AttachmentKinds.Video => "Video",
                _ => $"Belge: {(card.TryGetProperty("fileName", out var name) ? name.GetString() : null)}",
            };
        }
        return "Dosya";
    }

    public static StorefrontConversationMessageResponse ToMessageResponse(
        StorefrontChatMessage message, IReadOnlyDictionary<Guid, string> userNames, StorefrontMessageQuote? replyTo = null)
        => new(
            message.Id,
            RoleName(message.RoleCode),
            message.Content,
            ParseCards(message.CardsJson),
            message.SenderUserId is { } userId && userNames.TryGetValue(userId, out var name) ? name : null,
            message.CreatedDate,
            message.IsLiked,
            replyTo);

    public static JsonElement? ParseCards(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
