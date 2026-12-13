using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontMemberService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontCustomerService customerService,
    StorefrontOrderGatewayResolver gatewayResolver,
    ILogger<StorefrontMemberService> logger) : IStorefrontMemberService
{
    private const int MaxSavedAddresses = 5;

    /// <inheritdoc />
    public async Task<bool> RecognizeAsync(StorefrontWidget widget, StorefrontChatSession session, string? clientIp, CancellationToken cancellationToken = default)
    {
        if (session.CustomerId is not null || string.IsNullOrEmpty(session.VisitorPhone))
            return false;

        try
        {
            // Üye yalnız sipariş için aranır; sipariş alınamayan platformda sohbet üyesiz sürer.
            if (await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is not { } gateway)
                return false;

            var member = await gateway.FindMemberByPhoneAsync(widget.CompanyId, session.VisitorPhone, cancellationToken);
            if (member is null)
                return false;

            // Sitede adı eksik üye, ziyaretçinin sohbet başında yazdığı adla tamamlanır.
            if ((string.IsNullOrWhiteSpace(member.FirstName) || string.IsNullOrWhiteSpace(member.LastName))
                && StorefrontContactRules.SplitName(session.VisitorName, StorefrontContactRules.MaxNamePartLength) is { } name)
                member = member with { FirstName = name.FirstName, LastName = name.LastName };

            var customer = await customerService.SaveMemberAsync(widget, gateway.ProviderCode, session.VisitorPhone, member, clientIp, cancellationToken);
            if (customer is null)
                return false;

            session.CustomerId = customer.Id;
            session.IsCustomerRecognized = true;
            await sessionRepository.SaveChangesAsync();
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront ziyaretçisi sitedeki üyelerde aranamadı, sohbet üyesiz sürüyor: SessionId={SessionId}", session.Id);
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetSavedAddressesAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default)
    {
        // Siparişin üyesi müşterinin karşılığıdır; karşılığı olmayan müşteride adresin hangi üyeye ait olacağı kesin değildir.
        var source = customer.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId);
        if (source is null || customerService.GetMobile(customer) is not { } mobile)
            return [];

        try
        {
            // Karşılık e-postayla bulunmuş olabilir (başkasının e-postası yazılabilir): adres yalnız telefonu da aynı olan
            // üyeden okunur.
            var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
            var member = await gateway.FindMemberByPhoneAsync(widget.CompanyId, mobile, cancellationToken);
            if (member is null || member.ExternalId != source.ExternalCustomerId)
                return [];

            var addresses = await gateway.GetMemberAddressesAsync(widget.CompanyId, member.ExternalId, cancellationToken);
            return addresses
                .Where(customerService.CanStoreAddress)
                .DistinctBy(a => (a.City, a.District, a.AddressLine, a.RecipientName))
                .Take(MaxSavedAddresses)
                .ToList();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront müşterisinin sitedeki adresleri okunamadı, adres formla alınacak: CustomerId={CustomerId}", customer.Id);
            return [];
        }
    }
}
