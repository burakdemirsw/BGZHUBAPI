using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <inheritdoc />
public class StorefrontDraftOrderPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCartReminder> reminderRepository,
    StorefrontOrderPanelReader reader) : IStorefrontDraftOrderPanelService
{
    private const int MaxPageSize = 100;

    /// <inheritdoc />
    public async Task<StorefrontDraftOrderListResponse> GetListAsync(Guid userId, StorefrontDraftOrderListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        var now = DateTime.UtcNow;

        var filtered = ApplySearch(
            ApplyPeriod(DraftCarts(companyId), StorefrontPanelPeriod.Create(request.StartDate, request.EndDate)),
            StorefrontPanelSearch.Parse(request.Search));

        var cartCount = await ApplyStage(filtered, StorefrontDraftOrderStages.Cart).CountAsync(cancellationToken);
        var infoCount = await ApplyStage(filtered, StorefrontDraftOrderStages.Info).CountAsync(cancellationToken);
        var confirmCount = await ApplyStage(filtered, StorefrontDraftOrderStages.Confirm).CountAsync(cancellationToken);
        var paymentCount = await ApplyStage(filtered, StorefrontDraftOrderStages.Payment).CountAsync(cancellationToken);
        var counts = new StorefrontDraftOrderCountsResponse(
            cartCount + infoCount + confirmCount + paymentCount, cartCount, infoCount, confirmCount, paymentCount);

        var stage = request.Stage?.Trim().ToLowerInvariant();
        var totalCount = stage switch
        {
            StorefrontDraftOrderStages.Cart => cartCount,
            StorefrontDraftOrderStages.Info => infoCount,
            StorefrontDraftOrderStages.Confirm => confirmCount,
            StorefrontDraftOrderStages.Payment => paymentCount,
            _ => counts.All,
        };

        var sessions = sessionRepository.GetAll(tracking: false);
        var awaiting = AwaitingPaymentOrders();
        var rows = await ApplyStage(filtered, stage)
            .OrderByDescending(c => c.UpdatedDate)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.SessionId,
                c.CustomerId,
                c.ShippingAddressId,
                c.PaymentMethodCode,
                c.CurrencyCode,
                c.CreatedDate,
                c.UpdatedDate,
                IsAwaitingPayment = awaiting.Any(o => o.CartId == c.Id),
                Session = sessions
                    .Where(s => s.Id == c.SessionId)
                    .Select(s => new { s.CustomerId, s.VisitorPhone, s.VisitorName, s.LastSeenDate })
                    .FirstOrDefault(),
                Lines = c.Lines
                    .OrderBy(l => l.CreatedDate)
                    .Select(l => new { l.ProductName, l.Quantity, l.UnitPrice })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var contacts = await reader.GetContactsAsync(
            rows.Select(r => r.CustomerId ?? r.Session?.CustomerId).OfType<Guid>(), cancellationToken);
        var reminders = await GetRemindersAsync(rows.Select(r => r.Id).ToList(), cancellationToken);
        var items = rows.Select(r =>
            {
                var contact = (r.CustomerId ?? r.Session?.CustomerId) is { } customerId ? contacts.GetValueOrDefault(customerId) : null;
                return new StorefrontDraftOrderListItemResponse(
                    r.Id,
                    r.SessionId,
                    StageOf(r.CustomerId, r.ShippingAddressId, r.PaymentMethodCode, r.IsAwaitingPayment),
                    contact?.FullName ?? r.Session?.VisitorName,
                    contact?.Phone ?? VisitorPhone(r.Session?.VisitorPhone),
                    StorefrontConversationRules.IsOnline(r.Session?.LastSeenDate, now),
                    string.Join(", ", r.Lines.Select(l => l.ProductName).Distinct()),
                    r.Lines.Sum(l => l.Quantity),
                    r.Lines.Sum(l => l.UnitPrice * l.Quantity),
                    r.CurrencyCode,
                    r.CreatedDate,
                    r.UpdatedDate,
                    reminders.GetValueOrDefault(r.Id));
            })
            .ToList();

        return new StorefrontDraftOrderListResponse(items, totalCount, counts);
    }

    /// <inheritdoc />
    public async Task<StorefrontDraftOrderDetailResponse> GetDetailAsync(Guid userId, StorefrontOrderIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var cart = await DraftCarts(companyId)
            .Where(c => c.Id == request.Id)
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.DraftOrderNotFound;
        var session = await sessionRepository
            .GetWhere(s => s.Id == cart.SessionId, tracking: false)
            .Select(s => new { s.CustomerId, s.VisitorPhone, s.VisitorName, s.LastSeenDate })
            .FirstOrDefaultAsync(cancellationToken);

        var contact = (cart.CustomerId ?? session?.CustomerId) is { } customerId
            ? (await reader.GetContactsAsync([customerId], cancellationToken)).GetValueOrDefault(customerId)
            : null;
        var paymentMethodName = cart.PaymentMethodCode is { } paymentCode
            ? (await reader.GetPaymentMethodNamesAsync(cancellationToken)).GetValueOrDefault(paymentCode)
            : null;
        var isAwaitingPayment = await AwaitingPaymentOrders().AnyAsync(o => o.CartId == cart.Id, cancellationToken);
        var lines = cart.Lines
            .OrderBy(l => l.CreatedDate)
            .Select(l => new StorefrontOrderPanelLineResponse(
                l.ProductName, l.VariantDescription, l.StockCode, l.ImageUrl, l.ProductUrl, l.Quantity, l.UnitPrice, l.UnitPrice * l.Quantity))
            .ToList();

        return new StorefrontDraftOrderDetailResponse(
            cart.Id,
            cart.SessionId,
            StageOf(cart.CustomerId, cart.ShippingAddressId, cart.PaymentMethodCode, isAwaitingPayment),
            contact?.FullName ?? session?.VisitorName,
            contact?.Phone ?? VisitorPhone(session?.VisitorPhone),
            contact?.Email,
            StorefrontConversationRules.IsOnline(session?.LastSeenDate, DateTime.UtcNow),
            await reader.GetAddressAsync(cart.ShippingAddressId, cancellationToken),
            paymentMethodName,
            lines.Sum(l => l.LineTotal),
            cart.CurrencyCode,
            cart.CreatedDate,
            cart.UpdatedDate,
            lines,
            (await GetRemindersAsync([cart.Id], cancellationToken)).GetValueOrDefault(cart.Id));
    }

    /// <summary>Sepetlerin hatırlatma SMS'i (sepet başına en çok bir tane).</summary>
    private async Task<Dictionary<Guid, StorefrontCartReminderResponse>> GetRemindersAsync(IReadOnlyCollection<Guid> cartIds, CancellationToken cancellationToken)
    {
        var reminders = await reminderRepository
            .GetWhere(r => cartIds.Contains(r.CartId), tracking: false)
            .Select(r => new { r.CartId, r.StatusCode, r.SentDate, r.CreatedDate, r.OpenedDate, r.ErrorMessage })
            .ToListAsync(cancellationToken);
        return reminders.ToDictionary(
            r => r.CartId,
            r => new StorefrontCartReminderResponse(ReminderStatus(r.StatusCode), r.SentDate ?? r.CreatedDate, r.OpenedDate, r.ErrorMessage));
    }

    private static string ReminderStatus(byte statusCode) => statusCode switch
    {
        StorefrontCodes.CartReminderStatuses.Sending => "sending",
        StorefrontCodes.CartReminderStatuses.Sent => "sent",
        StorefrontCodes.CartReminderStatuses.Failed => "failed",
        _ => "skipped",
    };

    /// <summary>
    /// Dolu ve siparişe dönüşmemiş sepetler; sipariş kaydı açılan sepet Siparişler ekranındadır. Kartla ödemesi beklenen
    /// siparişi site henüz bilmez, sepeti taslak sayılır.
    /// </summary>
    private IQueryable<StorefrontCart> DraftCarts(Guid companyId)
    {
        var orders = orderRepository.GetAll(tracking: false);
        return cartRepository.GetWhere(
            c => c.CompanyId == companyId
                && c.StatusCode != StorefrontCodes.CartStatuses.Ordered
                && c.Lines.Any()
                && !orders.Any(o => o.CartId == c.Id && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment),
            tracking: false);
    }

    private IQueryable<StorefrontOrder> AwaitingPaymentOrders()
        => orderRepository.GetWhere(o => o.StatusCode == StorefrontCodes.OrderStatuses.AwaitingPayment, tracking: false);

    // Aşağıdaki iki metot aynı kuralı taşır: biri sorguda, biri okunan satırda.
    private IQueryable<StorefrontCart> ApplyStage(IQueryable<StorefrontCart> query, string? stage)
    {
        var awaiting = AwaitingPaymentOrders();
        if (stage == StorefrontDraftOrderStages.Payment)
            return query.Where(c => awaiting.Any(o => o.CartId == c.Id));

        var rest = query.Where(c => !awaiting.Any(o => o.CartId == c.Id));
        return stage switch
        {
            StorefrontDraftOrderStages.Cart => rest.Where(c => c.CustomerId == null),
            StorefrontDraftOrderStages.Info => rest.Where(c => c.CustomerId != null && (c.ShippingAddressId == null || c.PaymentMethodCode == null)),
            StorefrontDraftOrderStages.Confirm => rest.Where(c => c.CustomerId != null && c.ShippingAddressId != null && c.PaymentMethodCode != null),
            _ => query,
        };
    }

    private static string StageOf(Guid? customerId, Guid? shippingAddressId, string? paymentMethodCode, bool isAwaitingPayment)
    {
        if (isAwaitingPayment)
            return StorefrontDraftOrderStages.Payment;
        if (customerId is null)
            return StorefrontDraftOrderStages.Cart;
        return shippingAddressId is null || paymentMethodCode is null ? StorefrontDraftOrderStages.Info : StorefrontDraftOrderStages.Confirm;
    }

    private static IQueryable<StorefrontCart> ApplyPeriod(IQueryable<StorefrontCart> query, StorefrontPanelPeriod period)
    {
        if (period.From is { } from)
            query = query.Where(c => c.UpdatedDate >= from);
        if (period.To is { } to)
            query = query.Where(c => c.UpdatedDate < to);
        return query;
    }

    /// <summary>Ürün adı, müşteri adı, telefon / e-posta ve sohbet başında girilen ad soyad / telefonda arar.</summary>
    private IQueryable<StorefrontCart> ApplySearch(IQueryable<StorefrontCart> query, StorefrontPanelSearch? search)
    {
        if (search is null)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        var sessions = sessionRepository.GetAll(tracking: false);
        var customers = customerRepository.GetAll(tracking: false);
        var communications = communicationRepository.GetAll(tracking: false);
        return query.Where(cart =>
            cart.Lines.Any(l => l.ProductName.Contains(term))
            || sessions.Any(s => s.Id == cart.SessionId
                && ((hasDigits && s.VisitorPhone != null && s.VisitorPhone.Contains(digits))
                    || (s.VisitorName != null && s.VisitorName.Contains(term))
                    || customers.Any(c => c.Id == s.CustomerId && (c.FirstName + " " + c.LastName).Contains(term))
                    || communications.Any(c => c.CustomerId == s.CustomerId
                        && (c.CommAddress.Contains(term) || (hasDigits && c.NormalizedAddress.Contains(digits)))))));
    }

    /// <summary>Oturumda 5XXXXXXXXX tutulan telefon, müşteri kaydındaki gibi başında 0 ile gösterilir.</summary>
    private static string? VisitorPhone(string? normalized) => string.IsNullOrEmpty(normalized) ? null : "0" + normalized;

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
}
