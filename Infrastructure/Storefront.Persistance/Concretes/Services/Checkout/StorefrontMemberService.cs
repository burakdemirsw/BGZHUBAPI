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
    IStorefrontMemberLookupQueue lookupQueue,
    StorefrontMemberCache memberCache,
    ILogger<StorefrontMemberService> logger) : IStorefrontMemberService
{
    private const int MaxSavedAddresses = 5;
    private const int MaxPreviousAddresses = 20;

    /// <summary>Sıradaki aramada kimse beklemez: numarayla arama sitede 8-10 saniye sürebildiği için süresi uzundur.</summary>
    private static readonly TimeSpan QueuedSearchTimeout = TimeSpan.FromSeconds(30);

    /// <summary>"Siparişi tamamla"da süren aramanın en çok beklendiği süre.</summary>
    private static readonly TimeSpan QueuedSearchWait = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public async Task<bool> RecognizeAsync(StorefrontWidget widget, StorefrontChatSession session, string? clientIp, CancellationToken cancellationToken = default)
    {
        if (session.CustomerId is not null || string.IsNullOrEmpty(session.VisitorPhone))
            return false;

        // Telefon girilince başlayan arama sürüyorsa ikincisi açılmaz. Sonucu başka bir kapsamda yazıldığı için oturumun
        // müşterisi yeniden okunur.
        var isFinished = await lookupQueue.WaitAsync(session.Id, session.VisitorPhone, QueuedSearchWait, cancellationToken);
        await RefreshCustomerAsync(session, cancellationToken);
        if (session.CustomerId is not null)
            return session.IsCustomerRecognized;

        return (isFinished && await SearchAsync(widget, session, clientIp, null, cancellationToken) is not null)
            || await RecognizePreviousAsync(widget, session, cancellationToken);
    }

    /// <summary>
    /// Site numarayla üye bulamadıysa (geç cevap verdi, numara orada başka biçimde yazılmış) bu numaranın önceki sohbetlerdeki
    /// üye kaydına bakılır: üyesi bilinen müşteriden bilgileri yeniden istenmez.
    /// </summary>
    private async Task<bool> RecognizePreviousAsync(StorefrontWidget widget, StorefrontChatSession session, CancellationToken cancellationToken)
    {
        if (await customerService.FindMemberCustomerAsync(widget, session.VisitorPhone!, cancellationToken) is not { } customer)
            return false;

        session.CustomerId = customer.Id;
        session.IsCustomerRecognized = true;
        await sessionRepository.SaveChangesAsync();
        return true;
    }

    /// <summary>Başka bir kapsamda bulunan üyeyi bu istekteki oturuma yansıtır.</summary>
    private async Task RefreshCustomerAsync(StorefrontChatSession session, CancellationToken cancellationToken)
    {
        var current = await sessionRepository
            .GetWhere(s => s.Id == session.Id && s.VisitorPhone == session.VisitorPhone && s.CustomerId != null, tracking: false)
            .Select(s => new { s.CustomerId, s.IsCustomerRecognized })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null)
            return;

        session.CustomerId = current.CustomerId;
        session.IsCustomerRecognized = current.IsCustomerRecognized;
    }

    /// <summary>Oturumun telefonunu sitede arar; bulunan üyeyi müşteri olarak kaydedip oturuma bağlar. Bulunamazsa null.</summary>
    private async Task<StorefrontCustomer?> SearchAsync(StorefrontWidget widget, StorefrontChatSession session, string? clientIp, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        try
        {
            // Üye yalnız sipariş için aranır; sohbetten sipariş alınmıyorsa sohbet üyesiz sürer.
            var phone = session.VisitorPhone!;
            if (memberCache.IsMissing(widget.CompanyExtensionId, phone)
                || await gatewayResolver.FindForOrderingAsync(widget, cancellationToken) is not { } gateway)
                return null;

            var member = await gateway.FindMemberByPhoneAsync(widget.CompanyId, phone, cancellationToken, timeout);
            if (member is null)
            {
                memberCache.SetMissing(widget.CompanyExtensionId, phone);
                return null;
            }

            // Sitenin araması saniyeler sürer: bu sırada ziyaretçi başka bir istekte numarayı değiştirmiş ya da bilgilerini
            // formla girmiş olabilir; o durumda bulunan üye oturuma bağlanmaz.
            var isWaiting = await sessionRepository
                .GetWhere(s => s.Id == session.Id && s.CustomerId == null && s.VisitorPhone == phone, tracking: false)
                .AnyAsync(cancellationToken);
            if (!isWaiting)
                return null;

            // Sitede adı eksik üye, ziyaretçinin sohbet başında yazdığı adla tamamlanır.
            if ((string.IsNullOrWhiteSpace(member.FirstName) || string.IsNullOrWhiteSpace(member.LastName))
                && StorefrontContactRules.SplitName(session.VisitorName, StorefrontContactRules.MaxNamePartLength) is { } name)
                member = member with { FirstName = name.FirstName, LastName = name.LastName };

            var customer = await customerService.SaveMemberAsync(widget, gateway.ProviderCode, phone, member, clientIp, cancellationToken);
            if (customer is null)
                return null;

            session.CustomerId = customer.Id;
            session.IsCustomerRecognized = true;
            await sessionRepository.SaveChangesAsync();
            return customer;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront ziyaretçisi sitedeki üyelerde aranamadı, sohbet üyesiz sürüyor: SessionId={SessionId}", session.Id);
            return null;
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
        if (widget is null || await SearchAsync(widget, session, lookup.ClientIp, QueuedSearchTimeout, cancellationToken) is not { } customer)
            return;

        // Sohbet panelde açıksa müşteri bilgisi yenilensin (ziyaretçi bu arada yazmış olabilir).
        await notifier.NotifyAsync(session.CompanyId, new StorefrontChatActivityNotification(session.Id, StorefrontCodes.ActivityKinds.State, null));
        await ReadSiteAddressesAsync(widget, customer, lookup.Phone, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontSavedAddress>> GetSavedAddressesAsync(StorefrontWidget widget, StorefrontCustomer customer, CancellationToken cancellationToken = default)
    {
        if (customerService.GetMobile(customer) is not { } mobile)
            return [];

        var siteAddresses = await ReadSiteAddressesAsync(widget, customer, mobile, cancellationToken);
        if (siteAddresses is { Count: > 0 })
        {
            return siteAddresses
                .Select(a => new StorefrontSavedAddress(a.ExternalId, a.Title, a.RecipientName, a.City, a.District, a.AddressLine))
                .ToList();
        }

        // Site okunduysa ve üyenin adresi yoksa orada karşılığı olan adres silinmiştir; yalnız siteye hiç yazılmamış olan önerilir.
        var previous = await customerService.GetPreviousAddressesAsync(customer.Id, MaxPreviousAddresses, cancellationToken);
        return previous
            .Where(a => siteAddresses is null || a.Sources.All(s => s.CompanyExtensionId != widget.CompanyExtensionId))
            .Select(a => new StorefrontSavedAddress(
                StorefrontSavedAddress.PreviousId(a.Id),
                a.Title,
                $"{a.RecipientFirstName} {a.RecipientLastName}".Trim(),
                a.CityName,
                a.DistrictName,
                StorefrontAddressText.FullLine(a)))
            .DistinctBy(a => (a.City, a.District, a.AddressLine, a.RecipientName))
            .Take(MaxSavedAddresses)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<StorefrontCustomerAddress?> UseSavedAddressAsync(StorefrontWidget widget, StorefrontCustomer customer, string? savedAddressId, CancellationToken cancellationToken = default)
    {
        if (StorefrontSavedAddress.ParsePreviousId(savedAddressId) is { } addressId)
            return await customerService.UsePreviousAddressAsync(customer, addressId, cancellationToken);

        var siteAddresses = customerService.GetMobile(customer) is { } mobile
            ? await ReadSiteAddressesAsync(widget, customer, mobile, cancellationToken)
            : null;
        return siteAddresses?.FirstOrDefault(a => a.ExternalId == savedAddressId) is { } saved
            ? await customerService.SaveSavedAddressAsync(widget, customer, saved, cancellationToken)
            : null;
    }

    /// <summary>
    /// Üyenin sitedeki adresleri (önceden okunduysa bellekten). Okunamadıysa, müşterinin sitede karşılığı yoksa ya da üyenin
    /// telefonu müşterininki değilse null; üyenin adresi yoksa boş.
    /// </summary>
    private async Task<IReadOnlyList<StorefrontGatewaySavedAddress>?> ReadSiteAddressesAsync(StorefrontWidget widget, StorefrontCustomer customer, string mobile, CancellationToken cancellationToken)
    {
        // Siparişin üyesi müşterinin karşılığıdır; karşılığı olmayan müşteride adresin hangi üyeye ait olacağı kesin değildir.
        var memberId = customer.Sources.FirstOrDefault(s => s.CompanyExtensionId == widget.CompanyExtensionId)?.ExternalCustomerId;
        if (memberId is null)
            return null;
        if (memberCache.GetAddresses(widget.CompanyExtensionId, memberId, mobile) is { } cached)
            return cached;

        try
        {
            // Karşılık e-postayla bulunmuş olabilir (başkasının e-postası yazılabilir): adres yalnız telefonu da aynı olan
            // üyeden okunur. Üye kimliğiyle okunur; numarayla arama sitede saniyeler sürer.
            var gateway = await gatewayResolver.ResolveAsync(widget.CompanyExtensionId, cancellationToken);
            if (!await gateway.IsMemberPhoneAsync(widget.CompanyId, memberId, mobile, cancellationToken))
                return null;

            var addresses = (await gateway.GetMemberAddressesAsync(widget.CompanyId, memberId, cancellationToken))
                .Where(customerService.CanStoreAddress)
                .DistinctBy(a => (a.City, a.District, a.AddressLine, a.RecipientName))
                .Take(MaxSavedAddresses)
                .ToList();
            if (addresses.Count > 0)
                memberCache.SetAddresses(widget.CompanyExtensionId, memberId, mobile, addresses);
            return addresses;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Storefront müşterisinin sitedeki adresleri okunamadı: CustomerId={CustomerId}", customer.Id);
            return null;
        }
    }
}
