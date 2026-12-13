using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.Checkout;

/// <inheritdoc />
// Sonuç işlenirken iptal belirteci kullanılmaz: PayTR ya da tarayıcı bağlantıyı kesse de alınan ödeme yarıda bırakılmaz.
public class StorefrontPaymentResultService(
    IStorefrontRepository<StorefrontPayment> paymentRepository,
    IStorefrontRepository<StorefrontPaymentAccount> accountRepository,
    IStorefrontRepository<StorefrontPaymentMethod> methodRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontChatSession> sessionRepository,
    IStorefrontOrderPlacementService orderPlacement,
    StorefrontAssistantMessageWriter messageWriter,
    IPayTrClient payTrClient,
    ILogger<StorefrontPaymentResultService> logger) : IStorefrontPaymentResultService
{
    /// <summary>PayTR: müşteri ödemeyi tamamlamadan süre doldu ya da sayfadan ayrıldı. Sohbete mesaj yazılmaz.</summary>
    private const string AbandonedReasonCode = "6";
    private const int MaxUnresolved = 50;

    /// <summary>Bildirim normalde saniyeler içinde gelir; bu kadar süre gelmediyse PayTR'ye sorulur.</summary>
    private static readonly TimeSpan CheckAfter = TimeSpan.FromMinutes(3);
    /// <summary>Formun süresi bitince ödeme bulunamazsa hemen "ödenmedi" yapılmaz; banka onayı sürüyor olabilir.</summary>
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(10);
    /// <summary>Ödemesi alınan sipariş bu süredir "gönderiliyor"sa gönderim yarıda kalmıştır (ör. API yeniden başladı).</summary>
    private static readonly TimeSpan SendTimeout = TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public async Task<bool> HandleCallbackAsync(PayTrCallback callback)
    {
        if (!Guid.TryParseExact(callback.MerchantOid, "N", out var paymentId)
            || await FindAsync(paymentId) is not { } payment
            || await GetAccountAsync(payment.CompanyId) is not { } account)
        {
            logger.LogWarning("Storefront ödeme bildirimi bu sistemin ödemesine ait değil: {MerchantOid}", callback.MerchantOid);
            return false;
        }

        if (!payTrClient.IsCallbackValid(account, callback))
        {
            logger.LogWarning("Storefront ödeme bildiriminin imzası geçersiz: PaymentId={PaymentId}", paymentId);
            return false;
        }

        if (callback.Status == "success")
        {
            var kurus = long.Parse(callback.TotalAmount, NumberStyles.None, CultureInfo.InvariantCulture);
            await CompleteAsync(payment, kurus / 100m, callback.TestMode == "1");
        }
        else
        {
            await FailAsync(payment, callback.FailedReasonMessage, notifyVisitor: callback.FailedReasonCode != AbandonedReasonCode);
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<StorefrontPaymentReturn?> GetReturnAsync(Guid paymentId)
    {
        if (await FindAsync(paymentId) is not { } payment)
            return null;

        if (payment.StatusCode == StorefrontCodes.PaymentStatuses.Pending)
        {
            try
            {
                await CheckAsync(payment);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Bildirim aynı anda geldi; sonucu o işliyor.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Storefront ödemeden dönüşte sonuç işlenemedi: PaymentId={PaymentId}", paymentId);
            }
        }

        var status = await paymentRepository
            .GetWhere(p => p.Id == paymentId, tracking: false)
            .Select(p => p.StatusCode)
            .FirstAsync();
        var origin = await sessionRepository
            .GetWhere(s => s.Id == payment.SessionId, tracking: false)
            .Select(s => s.Origin)
            .FirstOrDefaultAsync();

        return new StorefrontPaymentReturn(
            status switch
            {
                StorefrontCodes.PaymentStatuses.Paid => StorefrontCardPaymentStatuses.Paid,
                StorefrontCodes.PaymentStatuses.Failed => StorefrontCardPaymentStatuses.Failed,
                _ => StorefrontCardPaymentStatuses.Pending,
            },
            StorefrontDomainRules.ResolveSiteUrl(origin, null));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetUnresolvedAsync(CancellationToken cancellationToken = default)
    {
        // Yöntem tanımlanmadıysa ödeme tablosu da okunmaz.
        var isUsed = await methodRepository
            .GetWhere(m => m.Code == StorefrontCodes.PaymentMethods.CardOnline, tracking: false)
            .AnyAsync(cancellationToken);
        if (!isUsed)
            return [];

        var now = DateTime.UtcNow;
        var createdBefore = now - CheckAfter;
        var sentBefore = now - SendTimeout;
        var orders = orderRepository.GetAll(tracking: false);
        return await paymentRepository
            .GetWhere(p =>
                (p.StatusCode == StorefrontCodes.PaymentStatuses.Pending && p.CreatedDate < createdBefore)
                || (p.StatusCode == StorefrontCodes.PaymentStatuses.Paid && p.PaidDate < sentBefore && p.ErrorMessage == null
                    && orders.Any(o => o.Id == p.OrderId && o.StatusCode == StorefrontCodes.OrderStatuses.Sending && o.ErrorMessage == null)),
                tracking: false)
            .OrderBy(p => p.CreatedDate)
            .Select(p => p.Id)
            .Take(MaxUnresolved)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ResolveAsync(Guid paymentId)
    {
        if (await FindAsync(paymentId) is not { } payment)
            return;

        if (payment.StatusCode == StorefrontCodes.PaymentStatuses.Paid)
        {
            var order = await GetOrderAsync(payment.OrderId);
            if (order is { StatusCode: StorefrontCodes.OrderStatuses.Sending, ErrorMessage: null })
                await WriteAsync(payment, await orderPlacement.HoldPaidAsync(order, payment, StorefrontPaidHoldReason.SendInterrupted));
            return;
        }

        if (payment.StatusCode != StorefrontCodes.PaymentStatuses.Pending || await CheckAsync(payment))
            return;
        if (payment.ExpireDate + GiveUpAfter < DateTime.UtcNow)
            await FailAsync(payment, "Süresi doldu, ödeme yapılmadı.", notifyVisitor: false);
    }

    /// <summary>Ödemeyi PayTR'ye sorar; başarılıysa işler ve true döner.</summary>
    private async Task<bool> CheckAsync(StorefrontPayment payment)
    {
        if (await GetAccountAsync(payment.CompanyId) is not { } account
            || await payTrClient.FindPaymentAsync(account, StorefrontPaymentRules.Reference(payment)) is not { } state)
            return false;

        await CompleteAsync(payment, state.PaidAmount, state.IsTest);
        return true;
    }

    private async Task CompleteAsync(StorefrontPayment payment, decimal paidAmount, bool isTest)
    {
        // Aynı bildirim yeniden gelebilir. Reddedilmiş ödeme ise aynı formda yeniden denenip sonradan ödenmiş olabilir.
        if (payment.StatusCode == StorefrontCodes.PaymentStatuses.Paid)
            return;

        if (isTest && !payment.IsTest)
        {
            // Mağazanın PayTR hesabı henüz canlı değil: para çekilmedi, sipariş verilmez.
            logger.LogError("Storefront ödemesi PayTR'de deneme olarak işlendi: PaymentId={PaymentId}", payment.Id);
            await FailAsync(payment, "PayTR ödemeyi deneme olarak işledi, para çekilmedi. PayTR mağazanızın canlı modda olduğunu kontrol edin.",
                notifyVisitor: true, visitorReason: string.Empty);
            return;
        }

        var order = await GetOrderAsync(payment.OrderId)
            ?? throw new InvalidOperationException($"Ödemenin siparişi bulunamadı: {payment.Id}");
        var now = DateTime.UtcNow;
        payment.StatusCode = StorefrontCodes.PaymentStatuses.Paid;
        payment.PaidAmount = paidAmount;
        payment.PaidDate = now;
        payment.IsTest = isTest;
        payment.ErrorMessage = null;
        payment.UpdatedDate = now;

        var isPlaced = order.StatusCode is StorefrontCodes.OrderStatuses.Sent or StorefrontCodes.OrderStatuses.Sending;
        var canSend = order.StatusCode == StorefrontCodes.OrderStatuses.AwaitingPayment
            && order.IdempotencyKey == payment.ConfirmationKey
            && paidAmount >= payment.Amount;
        if (canSend)
        {
            order.StatusCode = StorefrontCodes.OrderStatuses.Sending;
            order.UpdatedDate = now;
        }

        // Ödeme ve sipariş tek kayıtta değişir; aynı anda gelen ikinci bildirim burada hata alır, sipariş iki kez gönderilmez.
        await paymentRepository.SaveChangesAsync();

        var result = canSend
            ? await orderPlacement.SendPaidAsync(await GetSessionAsync(payment.SessionId), order, payment)
            : await orderPlacement.HoldPaidAsync(order, payment,
                isPlaced ? StorefrontPaidHoldReason.AlreadyPlaced : StorefrontPaidHoldReason.OrderChanged);
        await WriteAsync(payment, result);
    }

    /// <summary>
    /// Ödeme yapılamadı. Sipariş hâlâ bu ödemeyi bekliyorsa sohbete yazılır; müşteri bu arada başka yöntem seçtiyse yazılmaz.
    /// <paramref name="visitorReason"/> verilirse müşteriye kaydedilen neden yerine bu yazılır (boş: neden yazılmaz).
    /// </summary>
    private async Task FailAsync(StorefrontPayment payment, string? reason, bool notifyVisitor, string? visitorReason = null)
    {
        if (payment.StatusCode != StorefrontCodes.PaymentStatuses.Pending)
            return;

        payment.StatusCode = StorefrontCodes.PaymentStatuses.Failed;
        payment.ErrorMessage = Truncate(string.IsNullOrWhiteSpace(reason) ? "Ödeme yapılamadı." : reason.Trim());
        payment.UpdatedDate = DateTime.UtcNow;
        await paymentRepository.SaveChangesAsync();
        if (!notifyVisitor)
            return;

        var order = await GetOrderAsync(payment.OrderId);
        if (order is null || order.StatusCode != StorefrontCodes.OrderStatuses.AwaitingPayment || order.IdempotencyKey != payment.ConfirmationKey)
            return;

        var paymentName = await methodRepository
            .GetWhere(m => m.Code == order.PaymentMethodCode, tracking: false)
            .Select(m => m.Description)
            .FirstOrDefaultAsync() ?? order.PaymentMethodCode;
        var detail = (visitorReason ?? reason)?.Trim().TrimEnd('.');
        await WriteAsync(payment, new StorefrontActionResult(
            "Ödemeniz tamamlanmadı, siparişiniz verilmedi.",
            new StorefrontOrderResultCard(
                StorefrontCodes.OrderResultStatuses.PaymentFailed,
                null,
                order.GrandTotal,
                order.CurrencyCode,
                paymentName,
                null,
                (string.IsNullOrEmpty(detail) ? string.Empty : $"{detail}. ") + "Yeniden deneyebilir ya da başka bir ödeme yöntemi seçebilirsiniz.")));
    }

    /// <summary>Sonucu sohbete yazar; widget yeni mesajı yoklayarak alır.</summary>
    private async Task WriteAsync(StorefrontPayment payment, StorefrontActionResult result)
        => await messageWriter.AddAsync(await GetSessionAsync(payment.SessionId), result.Text, [result.Card], isDelivered: false);

    private Task<StorefrontPayment?> FindAsync(Guid paymentId)
        => paymentRepository.GetWhere(p => p.Id == paymentId).FirstOrDefaultAsync();

    private Task<StorefrontOrder?> GetOrderAsync(Guid orderId)
        => orderRepository.GetWhere(o => o.Id == orderId).Include(o => o.Lines).FirstOrDefaultAsync();

    private Task<StorefrontChatSession> GetSessionAsync(Guid sessionId)
        => sessionRepository.GetWhere(s => s.Id == sessionId).FirstAsync();

    private async Task<PayTrAccount?> GetAccountAsync(Guid companyId)
    {
        var account = await accountRepository
            .GetWhere(a => a.CompanyId == companyId && a.ProviderCode == StorefrontCodes.PaymentProviders.PayTr, tracking: false)
            .FirstOrDefaultAsync();
        return account is null ? null : StorefrontPaymentRules.ToPayTr(account);
    }

    private static string Truncate(string value)
        => value.Length <= StorefrontPaymentRules.MaxErrorLength ? value : value[..StorefrontPaymentRules.MaxErrorLength];
}
