using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>
/// Sohbette ziyaretçiye en son gösterilen sipariş durumu kartı. Sipariş bir kez bulunduysa sonraki soruda numarası yeniden
/// istenmez, değişmeyen kart da yeniden gösterilmez.
/// </summary>
public class StorefrontShownOrderReader(IStorefrontRepository<StorefrontChatMessage> messageRepository)
{
    /// <summary>Kart bu kadar mesaj içinde gösterildiyse ziyaretçi onu hâlâ görüyor sayılır.</summary>
    private const int RecentMessageCount = 10;

    private const string OrderStatusMarker = "\"type\":\"" + StorefrontCodes.CardTypes.OrderStatus + "\"";

    /// <summary>Son gösterilen karttaki sipariş numaraları; kart yoksa boş. Siparişin kime ait olduğunu çağıran yeniden denetler.</summary>
    public async Task<IReadOnlyList<string>> GetOrderNumbersAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var cardsJson = await messageRepository
            .GetWhere(m => m.SessionId == sessionId && m.RoleCode == StorefrontCodes.MessageRoles.Assistant
                && m.CardsJson != null && m.CardsJson.Contains(OrderStatusMarker), tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Select(m => m.CardsJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (FindCard(cardsJson) is not { } card || !card.TryGetProperty("orders", out var orders) || orders.ValueKind != JsonValueKind.Array)
            return [];

        return orders.EnumerateArray()
            .Select(o => o.TryGetProperty("orderNumber", out var number) ? number.GetString()?.Trim() : null)
            .OfType<string>()
            .Where(number => number.Length > 0)
            .ToList();
    }

    /// <summary>Aynı kart (aynı siparişler, durum ve kargo bilgisi) son mesajlarda gösterildi mi?</summary>
    public async Task<bool> IsRecentlyShownAsync(Guid sessionId, StorefrontOrderStatusCard card, CancellationToken cancellationToken)
    {
        var recent = await messageRepository
            .GetWhere(m => m.SessionId == sessionId, tracking: false)
            .OrderByDescending(m => m.CreatedDate)
            .Take(RecentMessageCount)
            .Select(m => m.CardsJson)
            .ToListAsync(cancellationToken);

        var shown = recent.Select(FindCard).FirstOrDefault(c => c is not null);
        return shown is { } last && last.GetRawText() == FindCard(StorefrontAssistantMessageWriter.SerializeCards([card]))?.GetRawText();
    }

    private static JsonElement? FindCard(string? cardsJson)
    {
        if (!StorefrontConversationRules.HasCard(cardsJson, StorefrontCodes.CardTypes.OrderStatus)
            || StorefrontConversationRules.ParseCards(cardsJson) is not { ValueKind: JsonValueKind.Array } cards)
            return null;

        foreach (var card in cards.EnumerateArray())
        {
            if (card.TryGetProperty("type", out var type) && type.GetString() == StorefrontCodes.CardTypes.OrderStatus)
                return card;
        }
        return null;
    }
}
