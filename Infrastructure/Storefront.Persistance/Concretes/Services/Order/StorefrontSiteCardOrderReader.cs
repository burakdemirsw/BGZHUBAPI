using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Siparişler → Kartla Ödendi: sohbette kartla ödemeyi seçip sitenin ödeme sayfasında ödeyen ziyaretçinin siparişi. Siparişi site
/// alır, sohbette kaydı yoktur; sohbetten sonra sitede verilen ve sohbetin sepetindeki ürünü taşıyan sipariş
/// (<see cref="StorefrontAttributedOrder.HasCartProduct"/>) aynı sohbette siparişten önce sitenin ödeme sayfası açıldıysa
/// (<c>site_checkout</c> kartı) sayılır. Sepet sonradan değişse de sipariş listeden düşmez. Ön sipariş (ödeme tamamlanmadı), iptal
/// ve iade sayılmaz (<see cref="StorefrontAttributionCodes.ExcludedTicimaxStatuses"/>). Ürünler ödeme sayfasına gönderilen
/// karttan okunur; tutar sitenin siparişinindir (ziyaretçinin sitede eklediği ürün, kargo, indirim dahil).
/// </summary>
public class StorefrontSiteCardOrderReader(
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    IStorefrontRepository<StorefrontChatMessage> messageRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    StorefrontOrderPanelReader reader)
{
    /// <summary>Sitenin ödeme sayfasını açan kartın mesajdaki işareti (kartlar JSON'da boşluksuz yazılır).</summary>
    private const string CheckoutCardMarker = "\"type\":\"" + StorefrontCodes.CardTypes.SiteCheckout + "\"";
    /// <summary>Siteden ve karttan para birimi okunamazsa (sepetin varsayılanı).</summary>
    private const string DefaultCurrencyCode = "TRY";

    /// <summary>Şirketin kartla ödenen siparişleri; dönem siparişin sitede verildiği güne, arama sipariş no / müşteri / üründedir.</summary>
    internal IQueryable<StorefrontAttributedOrder> Query(Guid companyId, StorefrontPanelPeriod period, StorefrontPanelSearch? search)
    {
        var excluded = StorefrontAttributionCodes.ExcludedTicimaxStatuses.ToList();
        var checkoutMessages = CheckoutMessages();
        var query = attributedRepository.GetWhere(
            a => a.CompanyId == companyId
                && a.HasCartProduct
                && (a.ExternalStatusCode == null || !excluded.Contains(a.ExternalStatusCode.Value))
                && checkoutMessages.Any(m => m.SessionId == a.SessionId && m.CreatedDate <= a.CreatedDate),
            tracking: false);

        if (period.From is { } from)
            query = query.Where(a => a.CreatedDate >= from);
        if (period.To is { } to)
            query = query.Where(a => a.CreatedDate < to);
        return ApplySearch(query, search);
    }

    /// <summary>Listedeki satırlar; sözlükte bulunmayan kimlik artık kartla ödenen sipariş sayılmıyordur.</summary>
    public async Task<Dictionary<Guid, StorefrontOrderListItemResponse>> GetListItemsAsync(
        Guid companyId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return [];

        var orders = await Query(companyId, StorefrontPanelPeriod.Create(null, null), null)
            .Where(a => ids.Contains(a.Id))
            .ToListAsync(cancellationToken);
        var info = await ReadInfoAsync(orders, cancellationToken);
        var paymentName = await GetPaymentNameAsync(cancellationToken);
        var cancelStatuses = await reader.GetCancelStatusesAsync(companyId, orders.Select(o => o.OrderNumber), cancellationToken);

        return orders.ToDictionary(o => o.Id, o =>
        {
            var (contact, card) = info[o.Id];
            return new StorefrontOrderListItemResponse(
                o.Id,
                o.SessionId,
                StorefrontPlacedOrderStatuses.SitePaid,
                o.OrderNumber,
                contact.FullName,
                contact.Phone,
                card?.ItemCount ?? 0,
                o.Amount ?? card?.Total ?? 0,
                o.CurrencyCode ?? card?.CurrencyCode ?? DefaultCurrencyCode,
                paymentName,
                o.CreatedDate,
                StorefrontCardPaymentStatuses.Paid,
                cancelStatuses.GetValueOrDefault(o.OrderNumber));
        });
    }

    /// <summary>Kartla ödenen siparişin ayrıntısı; böyle bir sipariş yoksa null.</summary>
    public async Task<StorefrontOrderDetailResponse?> GetDetailAsync(Guid companyId, Guid id, CancellationToken cancellationToken)
    {
        var order = await Query(companyId, StorefrontPanelPeriod.Create(null, null), null)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (order is null)
            return null;

        var (contact, card) = (await ReadInfoAsync([order], cancellationToken))[order.Id];
        var addressId = await cartRepository
            .GetWhere(c => c.SessionId == order.SessionId, tracking: false)
            .Select(c => c.ShippingAddressId)
            .FirstOrDefaultAsync(cancellationToken);
        var productTotal = card?.Total ?? 0;
        return new StorefrontOrderDetailResponse(
            order.Id,
            order.SessionId,
            StorefrontPlacedOrderStatuses.SitePaid,
            order.OrderNumber,
            contact.FullName,
            contact.Phone,
            contact.Email,
            await reader.GetAddressAsync(addressId, cancellationToken),
            await GetPaymentNameAsync(cancellationToken),
            productTotal,
            ShippingTotal: 0,
            PaymentFee: 0,
            order.Amount ?? productTotal,
            order.CurrencyCode ?? card?.CurrencyCode ?? DefaultCurrencyCode,
            CustomerNote: null,
            ErrorMessage: null,
            order.CreatedDate,
            SentDate: null,
            card?.Lines ?? [],
            Payments: [],
            DiscountTotal: 0,
            CouponCode: null);
    }

    private IQueryable<StorefrontChatMessage> CheckoutMessages()
        => messageRepository.GetWhere(m => m.CardsJson != null && m.CardsJson.Contains(CheckoutCardMarker), tracking: false);

    /// <summary>Sipariş no, sohbetteki müşterinin adı / telefonu ve sohbetin sepetindeki ürünün adında arar.</summary>
    private IQueryable<StorefrontAttributedOrder> ApplySearch(IQueryable<StorefrontAttributedOrder> query, StorefrontPanelSearch? search)
    {
        if (search is null)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        var sessions = sessionRepository.GetAll(tracking: false);
        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);
        var carts = cartRepository.GetAll(tracking: false);
        return query.Where(a =>
            a.OrderNumber.Contains(term)
            || sessions.Any(s => s.Id == a.SessionId
                && ((s.VisitorName != null && s.VisitorName.Contains(term))
                    || (hasDigits && ((s.VisitorPhone != null && s.VisitorPhone.Contains(digits))
                        || (s.VerifiedPhone != null && s.VerifiedPhone.Contains(digits))))
                    || customers.Any(c => c.Id == s.CustomerId && (c.FirstName + " " + c.LastName).Contains(term))
                    || communications.Any(c => c.CustomerId == s.CustomerId
                        && (c.CommAddress.Contains(term) || (hasDigits && c.NormalizedAddress.Contains(digits))))))
            || carts.Any(c => c.SessionId == a.SessionId && c.Lines.Any(l => l.ProductName.Contains(term))));
    }

    /// <summary>
    /// Siparişlerin müşterisi (sohbetteki müşteri kaydı, yoksa ziyaretçinin girdiği ad / telefon) ve siparişten önceki son ödeme
    /// sayfası kartı.
    /// </summary>
    private async Task<Dictionary<Guid, (StorefrontPanelContact Contact, CheckoutCard? Card)>> ReadInfoAsync(
        IReadOnlyCollection<StorefrontAttributedOrder> orders, CancellationToken cancellationToken)
    {
        var sessionIds = orders.Select(o => o.SessionId).Distinct().ToList();
        var sessions = await sessionRepository
            .GetWhere(s => sessionIds.Contains(s.Id), tracking: false)
            .Select(s => new { s.Id, s.CustomerId, s.VisitorName, s.VisitorPhone, s.VerifiedPhone })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var contacts = await reader.GetContactsAsync(sessions.Values.Select(s => s.CustomerId).OfType<Guid>(), cancellationToken);
        var cards = (await CheckoutMessages()
                .Where(m => sessionIds.Contains(m.SessionId))
                .Select(m => new { m.SessionId, m.CreatedDate, m.CardsJson })
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.SessionId);

        return orders.ToDictionary(o => o.Id, o =>
        {
            var session = sessions.GetValueOrDefault(o.SessionId);
            var contact = session?.CustomerId is { } customerId ? contacts.GetValueOrDefault(customerId) : null;
            var visitorPhone = session?.VerifiedPhone ?? session?.VisitorPhone;
            contact ??= new StorefrontPanelContact(
                string.IsNullOrWhiteSpace(session?.VisitorName) ? null : session.VisitorName.Trim(),
                visitorPhone is null ? null : "0" + visitorPhone,
                Email: null);
            var message = cards[o.SessionId]
                .Where(m => m.CreatedDate <= o.CreatedDate)
                .MaxBy(m => m.CreatedDate);
            return (contact, CheckoutCard.Parse(message?.CardsJson));
        });
    }

    private async Task<string?> GetPaymentNameAsync(CancellationToken cancellationToken)
        => (await reader.GetPaymentMethodNamesAsync(cancellationToken)).GetValueOrDefault(StorefrontCodes.PaymentMethods.CardOnline);

    /// <summary>Sitenin ödeme sayfasına gönderilen ürünler (<c>site_checkout</c> kartı).</summary>
    private sealed record CheckoutCard(IReadOnlyList<StorefrontOrderPanelLineResponse> Lines, int ItemCount, decimal Total, string? CurrencyCode)
    {
        /// <summary>Mesajın kartlarından ödeme sayfası kartını okur; yoksa ya da okunamazsa null.</summary>
        public static CheckoutCard? Parse(string? cardsJson)
        {
            if (string.IsNullOrEmpty(cardsJson))
                return null;
            try
            {
                using var document = JsonDocument.Parse(cardsJson);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                    return null;
                foreach (var card in document.RootElement.EnumerateArray())
                {
                    if (card.ValueKind != JsonValueKind.Object || Text(card, "type") != StorefrontCodes.CardTypes.SiteCheckout)
                        continue;

                    var lines = card.TryGetProperty("lines", out var items) && items.ValueKind == JsonValueKind.Array
                        ? items.EnumerateArray().Where(l => l.ValueKind == JsonValueKind.Object).Select(ToLine).ToList()
                        : [];
                    return new CheckoutCard(
                        lines,
                        Number(card, "itemCount") is { } count ? (int)count : lines.Sum(l => l.Quantity),
                        Number(card, "total") ?? lines.Sum(l => l.LineTotal),
                        Text(card, "currencyCode"));
                }
            }
            catch (JsonException)
            {
                // Bozuk kayıt: ürünler gösterilmez, sipariş yine listelenir
            }
            return null;
        }

        private static StorefrontOrderPanelLineResponse ToLine(JsonElement line)
        {
            var quantity = Math.Max(1, (int)(Number(line, "quantity") ?? 1));
            var total = Number(line, "lineTotal") ?? 0;
            return new StorefrontOrderPanelLineResponse(
                Text(line, "productName") ?? string.Empty,
                Text(line, "variantLabel"),
                StockCode: null,
                ImageUrl: null,
                ProductUrl: null,
                quantity,
                Math.Round(total / quantity, 2),
                total);
        }

        private static string? Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static decimal? Number(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)
                ? number
                : null;
    }
}
