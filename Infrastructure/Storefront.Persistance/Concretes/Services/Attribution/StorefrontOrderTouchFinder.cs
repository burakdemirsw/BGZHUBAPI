using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Attribution;

/// <summary>
/// Siteden okunan siparişin sohbetle karşılaştırılan bilgileri. OrderDate UTC; Phone 5XXXXXXXXX (cep telefonu değilse null);
/// ExternalMemberId misafir siparişinde null; ProductIds ürünlerin sitedeki numaraları.
/// </summary>
public sealed record StorefrontOrderContact(
    Guid CompanyId,
    Guid CompanyExtensionId,
    DateTime OrderDate,
    string? Phone,
    string? ExternalMemberId,
    IReadOnlySet<string> ProductIds);

/// <summary>
/// Siparişin bağlandığı sohbet; TouchDate siparişten önceki son ziyaretçi mesajı, MatchType StorefrontAttributionCodes.MatchTypes,
/// HasCartProduct siparişteki ürün o sohbetin sepetine eklenmişti.
/// </summary>
public sealed record StorefrontOrderTouch(Guid SessionId, Guid WidgetId, DateTime TouchDate, string MatchType, bool HasCartProduct);

/// <summary>
/// Siparişi veren kişinin, siparişten önceki 30 günde yazdığı sohbeti bulur. Telefonu ya da üyesi aynı olan sohbette siparişteki
/// bir ürün geçtiyse (kart ya da sohbetteki sepet) eşleşme kesin, geçmediyse olasıdır. Ürünün sepete eklendiği sohbet, yalnız
/// konuşulduğu sohbetten önce gelir.
/// </summary>
public sealed class StorefrontOrderTouchFinder(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontCartLine> cartLineRepository,
    IStorefrontRepository<StorefrontCustomerSource> customerSourceRepository)
{
    /// <summary>Aynı kişinin bakılacak en yeni sohbet sayısı.</summary>
    private const int MaxSessions = 20;
    /// <summary>Ürün kartlarında (bakılan ürün, önerilen ürün, beden) ürünün sitedeki numarası.</summary>
    private const string ProductIdProperty = "productId";

    /// <summary>
    /// Sitenin sohbetinde, verilen tarihten önceki 30 günde yazmış ve telefonu ya da üyesi bilinen ziyaretçi var mı? Yoksa hiçbir
    /// sipariş bağlanamaz; siteden sipariş okunmaz.
    /// </summary>
    public Task<bool> HasIdentifiedSessionAsync(Guid companyId, Guid companyExtensionId, DateTime until, CancellationToken cancellationToken)
    {
        var since = until.AddDays(-StorefrontAttributionCodes.WindowDays);
        return sessionRepository
            .GetWhere(s => s.CompanyId == companyId && s.Widget!.CompanyExtensionId == companyExtensionId && s.LastMessageDate >= since
                && (s.VisitorPhone != null || s.VerifiedPhone != null || s.CustomerId != null), tracking: false)
            .AnyAsync(cancellationToken);
    }

    public async Task<StorefrontOrderTouch?> FindAsync(StorefrontOrderContact contact, CancellationToken cancellationToken)
    {
        var (companyId, extensionId, until, phone, memberId, _) = contact;
        var since = until.AddDays(-StorefrontAttributionCodes.WindowDays);
        var customerIds = memberId is null
            ? []
            : await customerSourceRepository
                .GetWhere(c => c.CompanyExtensionId == extensionId && c.ExternalCustomerId == memberId, tracking: false)
                .Select(c => c.CustomerId)
                .ToListAsync(cancellationToken);
        if (phone is null && customerIds.Count == 0)
            return null;

        var sessions = await sessionRepository
            .GetWhere(s => s.CompanyId == companyId && s.Widget!.CompanyExtensionId == extensionId
                && ((phone != null && (s.VisitorPhone == phone || s.VerifiedPhone == phone))
                    || (s.CustomerId != null && customerIds.Contains(s.CustomerId.Value))), tracking: false)
            .Select(s => new
            {
                s.Id,
                s.WidgetId,
                IsSamePhone = phone != null && (s.VisitorPhone == phone || s.VerifiedPhone == phone),
                TouchDate = s.Messages
                    .Where(m => m.RoleCode == StorefrontCodes.MessageRoles.Visitor && m.CreatedDate >= since && m.CreatedDate <= until)
                    .Max(m => (DateTime?)m.CreatedDate),
            })
            .Where(s => s.TouchDate != null)
            .OrderByDescending(s => s.TouchDate)
            .Take(MaxSessions)
            .ToListAsync(cancellationToken);
        if (sessions.Count == 0)
            return null;

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var withCartProduct = await FindSessionsWithCartProductAsync(sessionIds, contact, cancellationToken);
        var withProduct = await FindSessionsWithProductAsync(sessionIds, contact.ProductIds, since, until, cancellationToken);
        var match = sessions.Find(s => withCartProduct.Contains(s.Id)) ?? sessions.Find(s => withProduct.Contains(s.Id)) ?? sessions[0];
        var matchType = withProduct.Contains(match.Id)
            ? StorefrontAttributionCodes.MatchTypes.Product
            : match.IsSamePhone ? StorefrontAttributionCodes.MatchTypes.Phone : StorefrontAttributionCodes.MatchTypes.Member;
        return new StorefrontOrderTouch(match.Id, match.WidgetId, match.TouchDate!.Value, matchType, withCartProduct.Contains(match.Id));
    }

    /// <summary>Siparişteki ürünlerden biri, siparişten önce bu sohbetin sepetine eklenmiş miydi?</summary>
    public async Task<bool> HasCartProductAsync(Guid sessionId, StorefrontOrderContact contact, CancellationToken cancellationToken)
        => (await FindSessionsWithCartProductAsync([sessionId], contact, cancellationToken)).Count > 0;

    /// <summary>
    /// Siparişteki ürünlerden birini siparişten önce sepetine ekleyen sohbetler. Sohbette siparişe dönen sepet sayılmaz: o satış
    /// zaten sohbette verilendir, sitedeki ikinci sipariş o sepetten değildir.
    /// </summary>
    private async Task<HashSet<Guid>> FindSessionsWithCartProductAsync(
        List<Guid> sessionIds, StorefrontOrderContact contact, CancellationToken cancellationToken)
    {
        if (contact.ProductIds.Count == 0)
            return [];

        var products = contact.ProductIds.ToList();
        var since = contact.OrderDate.AddDays(-StorefrontAttributionCodes.WindowDays);
        return await cartLineRepository
            .GetWhere(l => products.Contains(l.ExternalProductId) && l.CreatedDate >= since && l.CreatedDate <= contact.OrderDate
                && sessionIds.Contains(l.Cart!.SessionId) && l.Cart.StatusCode != StorefrontCodes.CartStatuses.Ordered, tracking: false)
            .Select(l => l.Cart!.SessionId)
            .ToHashSetAsync(cancellationToken);
    }

    /// <summary>Siparişteki ürünlerden biri, siparişten önce kartta ya da sepette geçen sohbetler.</summary>
    private async Task<HashSet<Guid>> FindSessionsWithProductAsync(
        List<Guid> sessionIds, IReadOnlySet<string> productIds, DateTime since, DateTime until, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
            return [];

        var products = productIds.ToList();
        var found = await cartLineRepository
            .GetWhere(l => products.Contains(l.ExternalProductId) && l.CreatedDate >= since && l.CreatedDate <= until
                && sessionIds.Contains(l.Cart!.SessionId), tracking: false)
            .Select(l => l.Cart!.SessionId)
            .ToHashSetAsync(cancellationToken);

        var messages = await messageRepository
            .GetWhere(m => sessionIds.Contains(m.SessionId) && m.CreatedDate >= since && m.CreatedDate <= until
                && m.CardsJson != null && m.CardsJson.Contains(ProductIdProperty), tracking: false)
            .Select(m => new { m.SessionId, m.CardsJson })
            .ToListAsync(cancellationToken);
        foreach (var message in messages.Where(m => !found.Contains(m.SessionId)))
        {
            if (HasProduct(message.CardsJson!, productIds))
                found.Add(message.SessionId);
        }

        return found;
    }

    private static bool HasProduct(string cardsJson, IReadOnlySet<string> productIds)
    {
        try
        {
            using var cards = JsonDocument.Parse(cardsJson);
            return HasProduct(cards.RootElement, productIds);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasProduct(JsonElement element, IReadOnlySet<string> productIds)
        => element.ValueKind switch
        {
            JsonValueKind.Array => element.EnumerateArray().Any(item => HasProduct(item, productIds)),
            JsonValueKind.Object => element.EnumerateObject().Any(property =>
                property.NameEquals(ProductIdProperty) ? productIds.Contains(property.Value.ToString()) : HasProduct(property.Value, productIds)),
            _ => false,
        };
}
