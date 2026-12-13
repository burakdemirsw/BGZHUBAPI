using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
public class StorefrontMemberService(
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontCustomerService customerService,
    IStorefrontChatNotifier notifier,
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

            var phone = session.VisitorPhone;
            var member = await gateway.FindMemberByPhoneAsync(widget.CompanyId, phone, cancellationToken);
            if (member is null)
                return false;

            // Sitenin araması saniyeler sürer: bu sırada ziyaretçi başka bir istekte numarayı değiştirmiş ya da bilgilerini
            // formla girmiş olabilir; o durumda bulunan üye oturuma bağlanmaz.
            var isWaiting = await sessionRepository
                .GetWhere(s => s.Id == session.Id && s.CustomerId == null && s.VisitorPhone == phone, tracking: false)
                .AnyAsync(cancellationToken);
            if (!isWaiting)
                return false;

            // Sitede adı eksik üye, ziyaretçinin sohbet başında yazdığı adla tamamlanır.
            if ((string.IsNullOrWhiteSpace(member.FirstName) || string.IsNullOrWhiteSpace(member.LastName))
                && StorefrontContactRules.SplitName(session.VisitorName, StorefrontContactRules.MaxNamePartLength) is { } name)
                member = member with { FirstName = name.FirstName, LastName = name.LastName };

            var customer = await customerService.SaveMemberAsync(widget, gateway.ProviderCode, phone, member, clientIp, cancellationToken);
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
    public async Task RecognizeQueuedAsync(StorefrontMemberLookup lookup, CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository
            .GetWhere(s => s.Id == lookup.SessionId)
            .FirstOrDefaultAsync(cancellationToken);
        // Arama sırada beklerken numara değişmiş, müşteri formla girilmiş ya da ziyaretçi engellenmiş olabilir.
        if (session is null || session.IsBlocked || session.CustomerId is not null || session.VisitorPhone != lookup.Phone)
            return;

        var widget = await widgetRepository
            .GetWhere(w => w.Id == session.WidgetId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        if (widget is null || !await RecognizeAsync(widget, session, lookup.ClientIp, cancellationToken))
            return;

        // Sohbet panelde açıksa müşteri bilgisi yenilensin (ziyaretçi bu arada yazmış olabilir).
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));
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
