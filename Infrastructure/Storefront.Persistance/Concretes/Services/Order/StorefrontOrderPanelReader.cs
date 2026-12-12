using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Customer;
using Storefront.Application.Repositories;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>Müşterinin adı ve iletişim bilgileri.</summary>
public sealed record StorefrontPanelContact(string? FullName, string? Phone, string? Email);

/// <summary>Siparişler ve Taslak Siparişler ekranlarının ortak okumaları: müşteri, adres, ödeme yönteminin adı.</summary>
public class StorefrontOrderPanelReader(
    IStorefrontRepository<StorefrontCustomer> customerRepository,
    IStorefrontRepository<StorefrontCustomerCommunication> communicationRepository,
    IStorefrontRepository<StorefrontCustomerAddress> addressRepository,
    IStorefrontRepository<StorefrontPaymentMethod> paymentMethodRepository)
{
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

    /// <summary>Ödeme yöntemi kodu → ekranda görünen adı.</summary>
    public async Task<Dictionary<string, string>> GetPaymentMethodNamesAsync(CancellationToken cancellationToken)
        => await paymentMethodRepository
            .GetAll(tracking: false)
            .ToDictionaryAsync(p => p.Code, p => p.Description, cancellationToken);
}
