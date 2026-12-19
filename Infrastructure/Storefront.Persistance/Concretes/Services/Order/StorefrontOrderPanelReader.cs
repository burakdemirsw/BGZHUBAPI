using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Customer;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>Müşterinin adı ve iletişim bilgileri.</summary>
public sealed record StorefrontPanelContact(string? FullName, string? Phone, string? Email);

/// <summary>Siparişler ve Taslak Siparişler ekranlarının ortak okumaları: müşteri, adres, ödeme yönteminin adı.</summary>
public class StorefrontOrderPanelReader(
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCustomerAddress> addressRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository,
    IStorefrontRepository<StorefrontPayment> paymentRepository,
    IStorefrontRepository<StorefrontOrderCancellation> cancellationRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository)
{
    /// <summary>
    /// Sosyal medya mesajlaşmasında verilen siparişlerin / açılan sepetlerin kanalı (oturum → "instagram"); site sohbetleri sözlükte
    /// yer almaz.
    /// </summary>
    public async Task<Dictionary<Guid, string>> GetChannelCodesAsync(IEnumerable<Guid> sessionIds, CancellationToken cancellationToken)
    {
        var ids = sessionIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await sessionRepository
            .GetWhere(s => ids.Contains(s.Id) && s.ChannelCode != null, tracking: false)
            .Select(s => new { s.Id, s.ChannelCode })
            .ToDictionaryAsync(s => s.Id, s => s.ChannelCode!, cancellationToken);
    }

    /// <summary>Müşterilerin iletişim bilgileri; bulunamayan müşteri sözlükte yer almaz.</summary>
    public async Task<Dictionary<Guid, StorefrontPanelContact>> GetContactsAsync(IEnumerable<Guid> customerIds, CancellationToken cancellationToken)
    {
        var ids = customerIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var customers = await customerRepository
            .GetWhere(c => ids.Contains(c.Id), tracking: false)
            .Select(c => new { c.Id, c.FirstName, c.LastName })
            .ToListAsync(cancellationToken);
        var communications = (await communicationRepository
                .GetWhere(c => ids.Contains(c.CustomerId), tracking: false)
                .Select(c => new { c.CustomerId, c.CommunicationTypeCode, c.CommAddress })
                .ToListAsync(cancellationToken))
            .ToLookup(c => (c.CustomerId, c.CommunicationTypeCode), c => c.CommAddress);

        return customers.ToDictionary(
            c => c.Id,
            c =>
            {
                var name = $"{c.FirstName} {c.LastName}".Trim();
                return new StorefrontPanelContact(
                    name.Length == 0 ? null : name,
                    communications[(c.Id, StorefrontCodes.CommunicationTypes.Mobile)].FirstOrDefault(),
                    communications[(c.Id, StorefrontCodes.CommunicationTypes.Email)].FirstOrDefault());
            });
    }

    /// <summary>Siparişin / sepetin adresi; sonradan pasife alınmış olsa da okunur.</summary>
    public async Task<StorefrontCustomerAddressResponse?> GetAddressAsync(Guid? addressId, CancellationToken cancellationToken)
    {
        if (addressId is not { } id)
            return null;

        var address = await addressRepository.GetWhere(a => a.Id == id, tracking: false).FirstOrDefaultAsync(cancellationToken);
        return address is null
            ? null
            : new StorefrontCustomerAddressResponse(
                address.AddressTypeCode == StorefrontCodes.AddressTypes.Billing ? "billing" : "shipping",
                address.Title,
                $"{address.RecipientFirstName} {address.RecipientLastName}".Trim(),
                address.RecipientPhone,
                address.CityName,
                address.DistrictName,
                address.QuarterName,
                address.Address,
                address.ZipCode,
                IsDefault: false);
    }

    /// <summary>Siparişlerin kartla ödeme denemeleri (eskiden yeniye). Kartla ödenmeyen sipariş için çağrılmaz.</summary>
    public async Task<ILookup<Guid, StorefrontOrderPaymentResponse>> GetPaymentsAsync(IEnumerable<Guid> orderIds, CancellationToken cancellationToken)
    {
        var ids = orderIds.ToList();
        var payments = ids.Count == 0
            ? []
            : await paymentRepository
                .GetWhere(p => ids.Contains(p.OrderId), tracking: false)
                .OrderBy(p => p.CreatedDate)
                .ToListAsync(cancellationToken);
        return payments.ToLookup(p => p.OrderId, p => new StorefrontOrderPaymentResponse(
            PaymentStatusName(p),
            StorefrontPaymentRules.Reference(p),
            p.Amount,
            p.PaidAmount,
            p.CurrencyCode,
            p.ErrorMessage,
            p.CreatedDate,
            p.PaidDate));
    }

    /// <summary>
    /// Sohbetten iptal edilen (ya da iptali istenen) siparişlerin son durumu: sitedeki sipariş no →
    /// <see cref="StorefrontOrderCancellationStatuses"/>. İptal edilmeyen sipariş sözlükte yer almaz.
    /// </summary>
    public async Task<Dictionary<string, string>> GetCancelStatusesAsync(
        Guid companyId, IEnumerable<string?> orderNumbers, CancellationToken cancellationToken)
    {
        var numbers = orderNumbers.OfType<string>().Distinct().ToList();
        if (numbers.Count == 0)
            return [];

        var cancellations = await cancellationRepository
            .GetWhere(c => c.CompanyId == companyId && numbers.Contains(c.OrderNumber), tracking: false)
            .OrderBy(c => c.CreatedDate)
            .Select(c => new { c.OrderNumber, c.IsRequest })
            .ToListAsync(cancellationToken);
        return cancellations
            .GroupBy(c => c.OrderNumber, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => StorefrontOrderCancellationStatuses.Of(g.Last().IsRequest), StringComparer.OrdinalIgnoreCase);
    }

    private static string PaymentStatusName(StorefrontPayment payment) => payment.StatusCode switch
    {
        StorefrontCodes.PaymentStatuses.Paid => payment.IsTest ? StorefrontCardPaymentStatuses.Test : StorefrontCardPaymentStatuses.Paid,
        StorefrontCodes.PaymentStatuses.Failed => StorefrontCardPaymentStatuses.Failed,
        _ => StorefrontCardPaymentStatuses.Pending,
    };

    /// <summary>Ödeme yöntemi kodu → ekranda görünen adı.</summary>
    public async Task<Dictionary<string, string>> GetPaymentMethodNamesAsync(CancellationToken cancellationToken)
        => await paymentMethodRepository
            .GetAll(tracking: false)
            .ToDictionaryAsync(p => p.Code, p => p.Description, cancellationToken);
}
