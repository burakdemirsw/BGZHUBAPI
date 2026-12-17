using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Report;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Order;
using TicimaxOrderService;
using Groups = Storefront.Application.DTOs.Report.StorefrontReportSalesGroups;

namespace Storefront.Persistance.Concretes.Services.Report;

/// <summary>
/// Raporlar → Sohbetten gelen satış: özet rakamlar, onları oluşturan siparişler ve sepette bekleyenler. Özet ile liste aynı
/// satırlardan çıkar, kutudaki sayı açılan listeyle hep tutar.
/// </summary>
public sealed class StorefrontReportSalesReader(
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontAttributedOrder> attributedRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    StorefrontOrderPanelReader panelReader)
{
    /// <summary>Özet; OrderRate çağıranda yazılır.</summary>
    internal async Task<StorefrontReportSales> GetSummaryAsync(Guid companyId, StorefrontPanelPeriod period, CancellationToken cancellationToken)
    {
        var groups = (await ReadAsync(companyId, period, cancellationToken)).ToLookup(r => r.Group);
        var inChat = ToRow(groups[Groups.InChat]);
        var fromCart = ToRow(groups[Groups.FromCart]);
        var indirect = ToRow(groups[Groups.Indirect]);
        var inCart = ToRow(groups[Groups.InCart]);
        var direct = Sum(inChat, fromCart);
        return new StorefrontReportSales(
            direct,
            inChat,
            fromCart,
            indirect,
            Sum(fromCart, indirect),
            ToRow(groups[Groups.Probable]),
            new StorefrontReportCartRow(inCart.Orders, inCart.Revenue),
            direct.Revenue + indirect.Revenue,
            groups[Groups.FromCart].Concat(groups[Groups.Indirect]).Count(r => !r.IsAmountConfirmed),
            groups[Groups.Cancelled].Count(),
            0,
            StorefrontAttributionCodes.WindowDays);
    }

    /// <summary>Siparişler ve sepette bekleyenler müşterisi ve durumuyla, en yeni önce.</summary>
    internal async Task<IReadOnlyList<StorefrontReportSalesOrder>> GetOrdersAsync(Guid companyId, StorefrontPanelPeriod period, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(companyId, period, cancellationToken);
        if (rows.Count == 0)
            return [];

        var sessionIds = rows.Select(r => r.SessionId).Distinct().ToList();
        var sessions = await sessionRepository
            .GetWhere(s => s.CompanyId == companyId && sessionIds.Contains(s.Id), tracking: false)
            .Select(s => new { s.Id, s.CustomerId, s.VisitorName, Phone = s.VerifiedPhone ?? s.VisitorPhone, s.IsCustomerRecognized })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        var contacts = await panelReader.GetContactsAsync(
            rows.Select(r => r.CustomerId).Concat(sessions.Values.Select(s => s.CustomerId)).OfType<Guid>(), cancellationToken);
        var cancelStatuses = await panelReader.GetCancelStatusesAsync(
            companyId, rows.Where(r => r.Group == Groups.InChat).Select(r => r.OrderNumber), cancellationToken);

        return rows
            .OrderByDescending(r => r.OrderDate)
            .Select(r =>
            {
                var session = sessions.GetValueOrDefault(r.SessionId);
                var contact = (r.CustomerId ?? session?.CustomerId) is { } customerId ? contacts.GetValueOrDefault(customerId) : null;
                return new StorefrontReportSalesOrder(
                    r.Group,
                    r.MatchType,
                    r.OrderNumber,
                    r.OrderDate,
                    r.Amount,
                    r.IsAmountConfirmed,
                    r.StatusCode is { } status ? TicimaxOrderStatusNames.All.GetValueOrDefault((WebSiparisDurumlari)status) : null,
                    r is { Group: Groups.InChat, OrderNumber: { } number } ? cancelStatuses.GetValueOrDefault(number) : null,
                    r.SessionId,
                    r.LastMessageDate,
                    StorefrontConversationRules.DisplayName(contact?.FullName, session?.VisitorName, session?.IsCustomerRecognized ?? false),
                    contact?.Phone ?? StorefrontConversationRules.VisitorPhone(session?.Phone),
                    r.ProductSummary,
                    r.CartStage);
            })
            .ToList();
    }

    private async Task<List<SalesRow>> ReadAsync(Guid companyId, StorefrontPanelPeriod period, CancellationToken cancellationToken)
    {
        var rows = await orderRepository
            .GetWhere(
                o => o.CompanyId == companyId && o.StatusCode == StorefrontCodes.OrderStatuses.Sent
                    && (o.SentDate ?? o.CreatedDate) >= period.From && (o.SentDate ?? o.CreatedDate) < period.To,
                tracking: false)
            .Select(o => new SalesRow(
                Groups.InChat, null, o.ExternalOrderNumber ?? o.ExternalOrderId, o.SentDate ?? o.CreatedDate, o.GrandTotal, true, null,
                o.SessionId, null, o.CustomerId))
            .ToListAsync(cancellationToken);

        var siteOrders = await attributedRepository
            .GetWhere(a => a.CompanyId == companyId && a.CreatedDate >= period.From && a.CreatedDate < period.To, tracking: false)
            .Select(a => new { a.MatchType, a.HasCartProduct, a.OrderNumber, a.CreatedDate, a.Amount, a.IsAmountConfirmed, a.ExternalStatusCode, a.SessionId, a.TouchDate })
            .ToListAsync(cancellationToken);
        rows.AddRange(siteOrders.Select(a => new SalesRow(
            GroupOf(a.MatchType, a.HasCartProduct, a.ExternalStatusCode), a.MatchType, a.OrderNumber, a.CreatedDate, a.Amount, a.IsAmountConfirmed,
            a.ExternalStatusCode, a.SessionId, a.TouchDate, null)));
        rows.AddRange(await ReadWaitingCartsAsync(companyId, period, cancellationToken));
        return rows;
    }

    /// <summary>
    /// Dönemde son kez değişen, siparişe dönmemiş sohbet sepetleri. Ürünü sonradan sitede alınan sepet beklemiyordur, satışı
    /// <see cref="Groups.FromCart"/>'tadır.
    /// </summary>
    private async Task<IEnumerable<SalesRow>> ReadWaitingCartsAsync(Guid companyId, StorefrontPanelPeriod period, CancellationToken cancellationToken)
    {
        var siteOrders = attributedRepository.GetAll(tracking: false);
        var carts = await cartRepository.GetDrafts(orderRepository, companyId)
            .Where(c => c.UpdatedDate >= period.From && c.UpdatedDate < period.To
                && !siteOrders.Any(a => a.CompanyId == companyId && a.SessionId == c.SessionId && a.HasCartProduct && a.CreatedDate >= c.UpdatedDate))
            .Select(c => new
            {
                c.SessionId,
                c.CustomerId,
                c.ShippingAddressId,
                c.PaymentMethodCode,
                c.UpdatedDate,
                Lines = c.Lines
                    .OrderBy(l => l.CreatedDate)
                    .Select(l => new { l.ProductName, l.Quantity, l.UnitPrice })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);
        return carts.Select(c => new SalesRow(
            Groups.InCart, null, null, c.UpdatedDate, c.Lines.Sum(l => l.UnitPrice * l.Quantity), true, null, c.SessionId, null, c.CustomerId)
        {
            ProductSummary = string.Join(", ", c.Lines.Select(l => l.ProductName).Distinct()),
            CartStage = StorefrontDraftCartQueries.StageOf(c.CustomerId, c.ShippingAddressId, c.PaymentMethodCode),
        });
    }

    private static string GroupOf(string matchType, bool hasCartProduct, int? statusCode)
        => statusCode is { } status && StorefrontAttributionCodes.ExcludedTicimaxStatuses.Contains(status) ? Groups.Cancelled
            : !StorefrontAttributionCodes.MatchTypes.Certain.Contains(matchType) ? Groups.Probable
            : hasCartProduct ? Groups.FromCart
            : Groups.Indirect;

    private static StorefrontReportSalesRow Sum(StorefrontReportSalesRow first, StorefrontReportSalesRow second)
        => new(first.Orders + second.Orders, first.Revenue + second.Revenue);

    private static StorefrontReportSalesRow ToRow(IEnumerable<SalesRow> rows)
    {
        var list = rows.ToList();
        return new StorefrontReportSalesRow(list.Count, list.Sum(r => r.Amount ?? 0));
    }

    private sealed record SalesRow(
        string Group,
        string? MatchType,
        string? OrderNumber,
        DateTime OrderDate,
        decimal? Amount,
        bool IsAmountConfirmed,
        int? StatusCode,
        Guid SessionId,
        DateTime? LastMessageDate,
        Guid? CustomerId)
    {
        /// <summary>Yalnız sepette bekleyende: ürünler ve müşterinin kaldığı adım.</summary>
        public string? ProductSummary { get; init; }
        public string? CartStage { get; init; }
    }
}
