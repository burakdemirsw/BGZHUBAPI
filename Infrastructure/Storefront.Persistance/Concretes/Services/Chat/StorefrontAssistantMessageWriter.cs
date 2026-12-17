using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Sohbete asistan mesajı ve kart işlemlerinin ziyaretçi adına yazdığı mesajı yazar, sohbetin özetini günceller ve açık panel
/// ekranlarına bildirir.
/// </summary>
public class StorefrontAssistantMessageWriter(
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontChatNotifier notifier)
{
    /// <summary>Kartlar CardsJson'a camelCase yazılır; widget aynı biçimi okur.</summary>
    private static readonly JsonSerializerOptions CardJson = new(JsonSerializerDefaults.Web);

    /// <summary>Widget'tan yazılan mesajlarda temsilci adı yoktur.</summary>
    private static readonly IReadOnlyDictionary<Guid, string> NoUserNames = new Dictionary<Guid, string>();

    public static string? SerializeCards(IReadOnlyList<StorefrontChatCard> cards)
        => cards.Count == 0 ? null : JsonSerializer.Serialize(cards, CardJson);

    /// <summary>
    /// Asistan mesajını kartlarıyla kaydeder (bağlamdaki bekleyen değişikliklerle birlikte). isDelivered: mesaj ziyaretçiye bu
    /// isteğin yanıtıyla gidiyor; false ise widget onu yoklayarak alır. updatesSummary false ise sohbetin son mesajı ve arşivi
    /// değişmez (temsilci bekleyen sohbet otomatik mesajla "Cevap Bekleyen"den düşmez). footer: mağazanın mesaj sonu metni
    /// (<see cref="StorefrontWidget.MessageFooter"/>); asistanın cevabında verilir, ziyaretçinin bastığı balonun yazısında verilmez.
    /// </summary>
    public async Task<StorefrontChatMessage> AddAsync(
        StorefrontChatSession session, string text, IReadOnlyList<StorefrontChatCard> cards, bool isDelivered = true, bool updatesSummary = true,
        string? footer = null)
    {
        var now = DateTime.UtcNow;
        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Assistant,
            Content = StorefrontMessageFooterRules.Append(text, footer),
            CardsJson = SerializeCards(cards),
            DeliveredDate = isDelivered ? now : null,
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);
        session.UpdatedDate = now;
        if (updatesSummary)
            StorefrontConversationRules.ApplyMessage(session, message);
        await messageRepository.SaveChangesAsync();
        await NotifyAsync(session, message);
        return message;
    }

    /// <summary>
    /// Kart işlemi ziyaretçi adına sohbete bir mesaj yazar (tahmini görselin fotoğrafı, "Bedenimi Bul" isteği, yazdığı ölçüler):
    /// asistan sonraki cevapta bilir, temsilci panelde görür. Yanıtta asistanın mesajından önce döner.
    /// </summary>
    public async Task<StorefrontChatMessage> AddVisitorAsync(StorefrontChatSession session, string text, IReadOnlyList<StorefrontChatCard> cards)
    {
        var now = DateTime.UtcNow;
        var message = new StorefrontChatMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            RoleCode = StorefrontCodes.MessageRoles.Visitor,
            Content = text,
            CardsJson = SerializeCards(cards),
            CreatedDate = now,
            UpdatedDate = now,
        };
        await messageRepository.AddAsync(message);
        session.UpdatedDate = now;
        StorefrontConversationRules.ApplyMessage(session, message);
        await messageRepository.SaveChangesAsync();
        await NotifyAsync(session, message);
        return message;
    }

    /// <summary>Şirketin açık panel ekranlarına yeni mesajı iletir (Sohbetler ekranı canlı güncellenir).</summary>
    public Task NotifyAsync(StorefrontChatSession session, StorefrontChatMessage message)
        => notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(
            session.Id,
            StorefrontCodes.ActivityKinds.Message,
            StorefrontConversationRules.ToMessageResponse(message, NoUserNames),
            IsMuted: session.IsMuted));
}
