using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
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

    /// <summary>Yeni mesajı oturumun özetine işler: son mesaj ve (ziyaretçi yazdıysa) okunmamış sayısı.</summary>
    public static void ApplyMessage(StorefrontChatSession session, StorefrontChatMessage message)
    {
        session.LastMessageDate = message.CreatedDate;
        session.LastMessagePreview = Preview(message.Content, !string.IsNullOrWhiteSpace(message.CardsJson));
        session.LastMessageRoleCode = message.RoleCode;
        if (message.RoleCode == StorefrontCodes.MessageRoles.Visitor)
            session.UnreadCount++;
    }

    /// <summary>Son görülme her yoklamada değil, aralıkla yazılır (veritabanına gereksiz yazma olmasın).</summary>
    public static bool ShouldWriteLastSeen(DateTime? lastSeenDate, DateTime now)
        => lastSeenDate is not { } seen || now - seen >= LastSeenWriteInterval;

    public static bool IsOnline(DateTime? lastSeenDate, DateTime now)
        => lastSeenDate is { } seen && now - seen <= TimeSpan.FromSeconds(OnlineWindowSeconds);

    /// <summary>Listede görünen tek satırlık metin; metni olmayan kart mesajı için kısa açıklama.</summary>
    public static string Preview(string? content, bool hasCards)
    {
        var text = Whitespace().Replace(content ?? string.Empty, " ").Trim();
        if (text.Length == 0)
            return hasCards ? "Kart gönderildi" : string.Empty;
        return text.Length <= PreviewMaxLength ? text : text[..(PreviewMaxLength - 1)] + "…";
    }

    public static StorefrontConversationMessageResponse ToMessageResponse(
        StorefrontChatMessage message, IReadOnlyDictionary<Guid, string> userNames)
        => new(
            message.Id,
            RoleName(message.RoleCode),
            message.Content,
            ParseCards(message.CardsJson),
            message.SenderUserId is { } userId && userNames.TryGetValue(userId, out var name) ? name : null,
            message.CreatedDate);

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
