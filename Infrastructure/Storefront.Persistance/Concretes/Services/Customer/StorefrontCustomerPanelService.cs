using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Customer;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Customer;

/// <inheritdoc />
public class StorefrontCustomerPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCustomerAddress> addressRepository,
    IStorefrontRepository<StorefrontCustomerDefault> defaultRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository) : IStorefrontCustomerPanelService
{
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 100;
    /// <summary>Telefonla aramada en az bu kadar rakam girilmişse rakamlar ayrıca aranır.</summary>
    private const int MinPhoneSearchDigits = 4;
    private const int NewCustomerDays = 30;
    /// <summary>Kartta gösterilen son sipariş / sohbet sayısı.</summary>
    private const int DetailRowLimit = 50;

    // ══════════════════════════════════════════════════════════════════════════════
    // Liste
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontCustomerListResponse> GetListAsync(Guid userId, StorefrontCustomerListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);
        var newSince = DateTime.UtcNow.AddDays(-NewCustomerDays);

        var companyCustomers = customerRepository.GetWhere(c => c.CompanyId == companyId && c.IsActive, tracking: false);
        var counts = new StorefrontCustomerCountsResponse(
            await companyCustomers.CountAsync(cancellationToken),
            await ApplyHasOrder(companyCustomers, true).CountAsync(cancellationToken),
            await companyCustomers.CountAsync(c => c.CreatedDate >= newSince, cancellationToken));

        var query = ApplySearch(ApplyHasOrder(companyCustomers, request.HasOrder), request.Search);
        var totalCount = await query.CountAsync(cancellationToken);

        var communications = communicationRepository.GetAll(tracking: false);
        var addresses = addressRepository.GetAll(tracking: false);
        var rows = await query
            .OrderByDescending(c => c.CreatedDate)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.FirstName,
                c.LastName,
                c.CreatedDate,
                Phone = communications
                    .Where(x => x.CustomerId == c.Id && x.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile)
                    .Select(x => x.CommAddress)
                    .FirstOrDefault(),
                Email = communications
                    .Where(x => x.CustomerId == c.Id && x.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Email)
                    .Select(x => x.CommAddress)
                    .FirstOrDefault(),
                Address = addresses
                    .Where(a => a.CustomerId == c.Id && a.IsActive)
                    .OrderBy(a => a.AddressTypeCode)
                    .ThenByDescending(a => a.CreatedDate)
                    .Select(a => new { a.CityName, a.DistrictName })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var orderSummaries = await GetOrderSummariesAsync(rows.Select(r => r.Id).ToList(), cancellationToken);
        var items = rows.Select(r =>
            {
                var orders = orderSummaries.GetValueOrDefault(r.Id);
                return new StorefrontCustomerListItemResponse(
                    r.Id,
                    FullName(r.FirstName, r.LastName),
                    r.Phone,
                    r.Email,
                    r.Address?.CityName,
                    r.Address?.DistrictName,
                    orders?.Count ?? 0,
                    orders?.Total,
                    orders?.CurrencyCode,
                    orders?.LastDate,
                    r.CreatedDate);
            })
            .ToList();

        return new StorefrontCustomerListResponse(items, totalCount, counts);
    }

    private IQueryable<StorefrontCustomer> ApplyHasOrder(IQueryable<StorefrontCustomer> query, bool? hasOrder)
    {
        if (hasOrder is not { } expected)
            return query;

        var orders = orderRepository.GetAll(tracking: false);
        return query.Where(c => orders.Any(o => o.CustomerId == c.Id && o.StatusCode == StorefrontCodes.OrderStatuses.Sent) == expected);
    }

    /// <summary>Ad, telefon, e-posta ve sipariş numarasında arar.</summary>
    private IQueryable<StorefrontCustomer> ApplySearch(IQueryable<StorefrontCustomer> query, string? search)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term))
            return query;
        if (term.Length > MaxSearchLength)
            term = term[..MaxSearchLength];

        // "0532 123 45 67" gibi yazılan telefon, kayıtlı numaranın rakamlarıyla da eşleşsin.
        var digits = new string(term.Where(char.IsDigit).ToArray()).TrimStart('0');
        var hasDigits = digits.Length >= MinPhoneSearchDigits;

        var communications = communicationRepository.GetAll(tracking: false);
        var orders = orderRepository.GetAll(tracking: false);
        return query.Where(c =>
            (c.FirstName + " " + c.LastName).Contains(term)
            || communications.Any(x => x.CustomerId == c.Id
                && (x.CommAddress.Contains(term) || (hasDigits && x.NormalizedAddress.Contains(digits))))
            || orders.Any(o => o.CustomerId == c.Id && o.ExternalOrderNumber != null && o.ExternalOrderNumber.Contains(term)));
    }

    private sealed record OrderSummary(int Count, decimal? Total, string? CurrencyCode, DateTime LastDate);

    /// <summary>Sitede oluşan (iletilen) siparişlerin müşteri bazında özeti; farklı para birimleri toplanmaz.</summary>
    private async Task<Dictionary<Guid, OrderSummary>> GetOrderSummariesAsync(List<Guid> customerIds, CancellationToken cancellationToken)
    {
        if (customerIds.Count == 0)
            return [];

        var groups = await orderRepository
            .GetWhere(o => customerIds.Contains(o.CustomerId) && o.StatusCode == StorefrontCodes.OrderStatuses.Sent, tracking: false)
            .GroupBy(o => new { o.CustomerId, o.CurrencyCode })
            .Select(g => new
            {
                g.Key.CustomerId,
                g.Key.CurrencyCode,
                Count = g.Count(),
                Total = g.Sum(o => o.GrandTotal),
                LastDate = g.Max(o => o.CreatedDate),
            })
            .ToListAsync(cancellationToken);

        return groups
            .GroupBy(g => g.CustomerId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var single = g.Count() == 1 ? g.First() : null;
                    return new OrderSummary(g.Sum(x => x.Count), single?.Total, single?.CurrencyCode, g.Max(x => x.LastDate));
                });
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Müşteri kartı
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<StorefrontCustomerDetailResponse> GetDetailAsync(Guid userId, StorefrontCustomerIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        // T.C. kimlik numarası okunmaz ve dönmez.
        var customer = await customerRepository
            .GetWhere(c => c.Id == request.Id && c.CompanyId == companyId && c.IsActive, tracking: false)
            .Select(c => new
            {
                c.Id,
                c.FirstName,
                c.LastName,
                c.IsIndividual,
                c.CompanyName,
                c.TaxOffice,
                c.TaxNumber,
                c.IsSendAdvertSms,
                c.IsSendAdvertMail,
                c.CreatedDate,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.CustomerNotFound;

        var contacts = await communicationRepository
            .GetWhere(c => c.CustomerId == customer.Id, tracking: false)
            .Select(c => new { c.CommunicationTypeCode, c.CommAddress, c.IsConfirmed })
            .ToListAsync(cancellationToken);
        var phone = contacts.FirstOrDefault(c => c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Mobile);

        return new StorefrontCustomerDetailResponse(
            customer.Id,
            FullName(customer.FirstName, customer.LastName),
            customer.IsIndividual,
            customer.CompanyName,
            customer.TaxOffice,
            customer.TaxNumber,
            phone?.CommAddress,
            phone?.IsConfirmed ?? false,
            contacts.FirstOrDefault(c => c.CommunicationTypeCode == StorefrontCodes.CommunicationTypes.Email)?.CommAddress,
            customer.IsSendAdvertSms,
            customer.IsSendAdvertMail,
            customer.CreatedDate,
            await GetAddressesAsync(customer.Id, cancellationToken),
            await GetOrdersAsync(customer.Id, cancellationToken),
            await GetConversationsAsync(companyId, customer.Id, cancellationToken));
    }

    private async Task<List<StorefrontCustomerAddressResponse>> GetAddressesAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var defaults = await defaultRepository
            .GetWhere(d => d.CustomerId == customerId, tracking: false)
            .Select(d => new { d.ShippingAddressId, d.BillingAddressId })
            .FirstOrDefaultAsync(cancellationToken);
        var addresses = await addressRepository
            .GetWhere(a => a.CustomerId == customerId && a.IsActive, tracking: false)
            .OrderBy(a => a.AddressTypeCode)
            .ThenByDescending(a => a.CreatedDate)
            .ToListAsync(cancellationToken);

        return addresses.Select(a => new StorefrontCustomerAddressResponse(
                a.AddressTypeCode == StorefrontCodes.AddressTypes.Billing ? "billing" : "shipping",
                a.Title,
                FullName(a.RecipientFirstName, a.RecipientLastName),
                a.RecipientPhone,
                a.CityName,
                a.DistrictName,
                a.QuarterName,
                a.Address,
                a.ZipCode,
                a.Id == defaults?.ShippingAddressId || a.Id == defaults?.BillingAddressId))
            .ToList();
    }

    private async Task<List<StorefrontCustomerOrderResponse>> GetOrdersAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var paymentMethods = paymentMethodRepository.GetAll(tracking: false);
        var orders = await orderRepository
            .GetWhere(o => o.CustomerId == customerId, tracking: false)
            .OrderByDescending(o => o.CreatedDate)
            .Take(DetailRowLimit)
            .Select(o => new
            {
                o.SessionId,
                o.StatusCode,
                o.ExternalOrderNumber,
                o.GrandTotal,
                o.CurrencyCode,
                PaymentMethodName = paymentMethods.Where(p => p.Code == o.PaymentMethodCode).Select(p => p.Description).FirstOrDefault(),
                o.ErrorMessage,
                o.CreatedDate,
            })
            .ToListAsync(cancellationToken);

        return orders.Select(o => new StorefrontCustomerOrderResponse(
                o.SessionId,
                new StorefrontConversationOrderResponse(
                    StorefrontConversationRules.OrderStatusName(o.StatusCode),
                    o.ExternalOrderNumber,
                    o.GrandTotal,
                    o.CurrencyCode,
                    o.PaymentMethodName,
                    o.ErrorMessage,
                    o.CreatedDate)))
            .ToList();
    }

    private async Task<List<StorefrontCustomerConversationResponse>> GetConversationsAsync(Guid companyId, Guid customerId, CancellationToken cancellationToken)
        => await sessionRepository
            .GetWhere(s => s.CompanyId == companyId && s.CustomerId == customerId && s.LastMessageDate != null, tracking: false)
            .OrderByDescending(s => s.LastMessageDate)
            .Take(DetailRowLimit)
            .Select(s => new StorefrontCustomerConversationResponse(s.Id, s.LastMessagePreview, s.LastMessageDate, s.MessageCount))
            .ToListAsync(cancellationToken);

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    private static string FullName(string firstName, string lastName) => $"{firstName} {lastName}".Trim();
}
