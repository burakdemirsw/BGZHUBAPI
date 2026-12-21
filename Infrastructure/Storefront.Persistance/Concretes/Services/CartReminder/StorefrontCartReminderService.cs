using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderTracking.Application.Services;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Sms;
using Storefront.Persistance.Context.Configurations;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.CartReminderStatuses;

namespace Storefront.Persistance.Concretes.Services.CartReminder;

/// <inheritdoc />
public class StorefrontCartReminderService(
    IStorefrontRepository<StorefrontCart> cartRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCartReminder> reminderRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontProductService productService,
    IStorefrontBlockedPhoneService blockedPhoneService,
    IOrderTrackingOrderReader orderReader,
    ISubscriptionServiceGate subscriptionGate,
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontSmsSender smsSender,
    ILogger<StorefrontCartReminderService> logger) : IStorefrontCartReminderService
{
    private const int MaxPerRun = 50;
    /// <summary>Gece ya da kesinti yüzünden zamanında gidemeyen hatırlatma bu kadar geciktiyse artık gönderilmez.</summary>
    private static readonly TimeSpan SendWindow = TimeSpan.FromHours(24);
    /// <summary>Widget'ı bu süre içinde istek atan ziyaretçi hâlâ sitededir; hatırlatma ayrılınca gider.</summary>
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(10);
    /// <summary>Aynı numaraya bu süre içinde ikinci sepet için de hatırlatma gitmez.</summary>
    private static readonly TimeSpan SamePhoneInterval = TimeSpan.FromDays(7);
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan SiteOrderTimeout = TimeSpan.FromSeconds(15);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default)
    {
        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        var widgets = await widgetRepository
            // Test modunda gitmez: SMS'teki bağlantı müşteriyi sitede görünmeyen sohbete götürürdü
            .GetWhere(w => w.IsActive && !w.IsTestMode && w.IsOrderEnabled && w.IsCartReminderEnabled && w.StockAlertSmsCompanyExtensionId != null && !stopped.Contains(w.CompanyId), tracking: false)
            .ToListAsync(cancellationToken);

        var due = new List<Guid>();
        foreach (var widget in widgets)
        {
            due.AddRange(await DueCarts(widget, DateTime.UtcNow)
                .OrderByDescending(c => c.UpdatedDate)
                .Select(c => c.Id)
                .Take(MaxPerRun - due.Count)
                .ToListAsync(cancellationToken));
            if (due.Count >= MaxPerRun)
                break;
        }

        return due;
    }

    /// <inheritdoc />
    public async Task<bool> SendAsync(Guid cartId, CancellationToken cancellationToken = default)
    {
        var cart = await cartRepository.GetWhere(c => c.Id == cartId, tracking: false).Include(c => c.Lines).FirstOrDefaultAsync(cancellationToken);
        if (cart is null)
            return false;

        var session = await sessionRepository.GetWhere(s => s.Id == cart.SessionId, tracking: false).FirstAsync(cancellationToken);
        var widget = await widgetRepository.GetWhere(w => w.Id == session.WidgetId, tracking: false).FirstOrDefaultAsync(cancellationToken);
        // Sıra beklerken sipariş verilmiş, ziyaretçi dönmüş ya da aynı numaranın başka sepeti hatırlatılmış olabilir.
        if (widget is not { IsActive: true, IsTestMode: false, IsCartReminderEnabled: true, StockAlertSmsCompanyExtensionId: { } terminalId }
            || !await DueCarts(widget, DateTime.UtcNow).AnyAsync(c => c.Id == cartId, cancellationToken))
            return false;

        var phone = session.AdvertSmsPhone!;
        var terminal = await referenceRepository.GetEnabledExtensionAsync(terminalId, cancellationToken);
        var gateway = await gatewayResolver.FindForOrderingAsync(widget, cancellationToken);
        if (terminal is null || gateway is null)
        {
            logger.LogWarning("Sepet hatırlatması gönderilemedi: SMS terminali kapalı ya da sitede sipariş alınamıyor. WidgetId={WidgetId}", widget.Id);
            return false;
        }

        if (await blockedPhoneService.FindAsync(widget.CompanyId, phone, cancellationToken) is not null)
            return await SkipAsync(cart, phone, "Numara engelli.");
        // Sitenin ödeme sayfasında verilen sipariş görülemeyen platformda (Shopify) siparişini vermiş müşteri bilinmez; ayar ekranında da kapalıdır.
        if (!StorefrontPaymentRules.CanRemindCarts(gateway))
            return await SkipAsync(cart, phone, "Sipariş sitenin ödeme sayfasında verilir; verilip verilmediği bilinmiyor.");

        var lines = await GetAvailableLinesAsync(widget, cart, cancellationToken);
        if (lines.Count == 0)
            return await SkipAsync(cart, phone, "Sepetteki ürünler artık satışta değil.");
        if (gateway.CanReadMemberOrders && await HasOrderedOnSiteAsync(widget, gateway, cart, phone, cancellationToken))
            return await SkipAsync(cart, phone, "Müşteri sitede sipariş verdi.");

        var code = StorefrontTokens.NewReminderCode();
        var reminder = NewReminder(cart, phone, Statuses.Sending, StorefrontTokens.Hash(code));
        if (!await TrySaveAsync(reminder))
            return false;

        var result = await smsSender.SendAsync(
            new StorefrontSms(
                widget.CompanyId, session.Id, StorefrontCodes.SmsTypes.CartReminder, phone,
                StorefrontCartReminderText.Build(widget, lines, StorefrontCartReminderText.Link(widget, session.Origin, code)),
                ExtensionCodeNormalizer.Normalize(terminal.Code), Secret: code),
            cancellationToken);

        reminder.StatusCode = result.IsSuccess ? Statuses.Sent : Statuses.Failed;
        reminder.SentDate = result.IsSuccess ? DateTime.UtcNow : null;
        reminder.ErrorMessage = result.IsSuccess ? null : Truncate(result.ErrorMessage ?? result.ErrorCode ?? "SMS gönderilemedi.");
        reminder.UpdatedDate = DateTime.UtcNow;
        await reminderRepository.SaveChangesAsync();
        return result.IsSuccess;
    }

    /// <summary>
    /// Hatırlatılacak sepetler: dolu, siparişe dönmemiş (kartla ödemek için siteye geçen dahil; siparişi sitede verdiyse gönderirken elenir), ziyaretçisi izin vermiş, sohbeti temsilcide
    /// olmayan ve daha önce hatırlatılmamış. Taslak Siparişler'deki tanımla aynı sepetlerdir.
    /// </summary>
    private IQueryable<StorefrontCart> DueCarts(StorefrontWidget widget, DateTime now)
    {
        var dueBefore = now.AddHours(-widget.CartReminderHours);
        var dueAfter = dueBefore - SendWindow;
        var offlineBefore = now - OnlineWindow;
        var samePhoneAfter = now - SamePhoneInterval;
        var orders = orderRepository.GetWhere(o => o.CompanyId == widget.CompanyId, tracking: false);
        var reminders = reminderRepository.GetWhere(r => r.CompanyId == widget.CompanyId, tracking: false);
        var allSessions = sessionRepository.GetWhere(s => s.CompanyId == widget.CompanyId, tracking: false);
        var sessions = allSessions.Where(s => s.WidgetId == widget.Id
            && s.AdvertSmsPhone != null
            && s.LastActivityDate <= dueBefore && s.LastActivityDate > dueAfter
            && (s.LastSeenDate == null || s.LastSeenDate <= offlineBefore)
            && !s.IsBlocked && !s.IsAiPaused && s.OperatorRequestedDate == null);

        return from cart in cartRepository.GetWhere(c => c.CompanyId == widget.CompanyId, tracking: false)
               join session in sessions on cart.SessionId equals session.Id
               where cart.StatusCode == StorefrontCodes.CartStatuses.Open
                   && cart.Lines.Any()
                   && !orders.Any(o => o.CartId == cart.Id && o.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment)
                   && !reminders.Any(r => r.CartId == cart.Id
                       || (r.Phone == session.AdvertSmsPhone && r.StatusCode != Statuses.Skipped && r.CreatedDate > samePhoneAfter))
                   // Aynı kişi bu sepetten sonra başka bir sohbetten sipariş verdi.
                   && !orders.Any(o => o.CreatedDate >= cart.UpdatedDate
                       && o.StatusCode == StorefrontCodes.OrderStatuses.Sent
                       && allSessions.Any(other => other.Id == o.SessionId
                           && (other.AdvertSmsPhone == session.AdvertSmsPhone || other.VisitorPhone == session.AdvertSmsPhone)))
               select cart;
    }

    /// <summary>Sepetin şu anda satın alınabilen satırları (fiyatı ve stoğu siteden okunur).</summary>
    private async Task<List<StorefrontCartLine>> GetAvailableLinesAsync(StorefrontWidget widget, StorefrontCart cart, CancellationToken cancellationToken)
    {
        var available = new List<StorefrontCartLine>();
        foreach (var lines in cart.Lines.OrderBy(l => l.CreatedDate).GroupBy(l => l.ExternalProductId))
        {
            var product = await productService.GetProductAsync(widget, lines.Key, cancellationToken);
            if (product is not { IsActive: true })
                continue;

            available.AddRange(lines.Where(line => product.Variants.Any(v => v.ExternalVariantId == line.ExternalVariantId && v.IsAvailable)));
        }

        return available;
    }

    /// <summary>
    /// Müşteri alışverişini sohbet yerine sitenin kendi sepetinden tamamlamış olabilir. Site cevap vermezse hatırlatma yine gider.
    /// </summary>
    private async Task<bool> HasOrderedOnSiteAsync(
        StorefrontWidget widget, IStorefrontOrderGateway gateway, StorefrontCart cart, string phone, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SiteOrderTimeout);
        try
        {
            if (await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, timeout.Token) is not { } extension
                || await gateway.FindMemberByPhoneAsync(widget.CompanyId, phone, timeout.Token) is not { } member)
                return false;

            var orders = await orderReader.ReadByCustomerAsync(widget.CompanyId, extension.Id, member.ExternalId, 1, timeout.Token);
            // Sitenin sipariş tarihi Türkiye saatidir.
            return orders.FirstOrDefault()?.OrderDate is { } orderDate && orderDate >= StorefrontWorkingHours.ToTurkeyTime(cart.CreatedDate);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sepet hatırlatmasından önce sitedeki siparişlere bakılamadı: CartId={CartId}", cart.Id);
            return false;
        }
    }

    private async Task<bool> SkipAsync(StorefrontCart cart, string phone, string reason)
    {
        var reminder = NewReminder(cart, phone, Statuses.Skipped, codeHash: null);
        reminder.ErrorMessage = reason;
        await TrySaveAsync(reminder);
        return false;
    }

    private static StorefrontCartReminder NewReminder(StorefrontCart cart, string phone, byte status, string? codeHash)
    {
        var now = DateTime.UtcNow;
        return new StorefrontCartReminder
        {
            Id = Guid.NewGuid(),
            CompanyId = cart.CompanyId,
            CartId = cart.Id,
            SessionId = cart.SessionId,
            Phone = phone,
            StatusCode = status,
            CodeHash = codeHash,
            ExpireDate = now + LinkLifetime,
            CreatedDate = now,
            UpdatedDate = now,
        };
    }

    /// <summary>Kayıt SMS'ten önce yazılır; sepetin kaydı zaten varsa (başka çalışma üstlendi) false.</summary>
    private async Task<bool> TrySaveAsync(StorefrontCartReminder reminder)
    {
        try
        {
            await reminderRepository.AddAsync(reminder);
            await reminderRepository.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Sepet hatırlatması zaten kayıtlı: CartId={CartId}", reminder.CartId);
            reminderRepository.Remove(reminder);
            return false;
        }
    }

    private static string Truncate(string value)
        => value.Length <= StorefrontCartReminderConfiguration.MaxErrorMessageLength ? value : value[..StorefrontCartReminderConfiguration.MaxErrorMessageLength];
}
