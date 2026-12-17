using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;
using Domain.Exceptions;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Reasons = CartReminder.Domain.Constants.CartReminderCodes.Reasons;
using Statuses = CartReminder.Domain.Constants.CartReminderCodes.MessageStatuses;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Tek bir hatırlatmayı gönderir. <b>Bir siparişe yalnız bir SMS gider:</b> kayıt önce veritabanında ayrılır (Gönderiliyor), aynı
/// anda çalışan ikinci tur ya da panel kullanıcısı onu alamaz; SMS firmasının cevabı alınamazsa ya da sonuç yazılamazsa kayıt bir
/// daha gönderilmez. Her gönderim kendi DI kapsamında çalışır (<see cref="CartReminderSendRunner"/>).
/// </summary>
public sealed class CartReminderSender(
    ICartReminderRepository<CartReminderMessage> messageRepository,
    ICartReminderRepository<CartReminderVoucherSetting> voucherRepository,
    ICartReminderReferenceRepository referenceRepository,
    CartReminderSourceResolver sourceResolver,
    ISmsSenderService smsSender,
    ILogger<CartReminderSender> logger)
{
    /// <summary>SMS firmasına ulaşılamadı ya da cevap gelmedi; SMS gitmiş olabilir.</summary>
    private const string SmsNoAnswerErrorCode = "SMS_HTTP";

    /// <summary>Sipariş siteden okunamazsa yeniden denemeden önce beklenen süre (dk).</summary>
    private const int SourceRetryMinutes = 10;

    private const int MaxReasonLength = 1000;

    /// <param name="isManual">
    /// Panelden gönderim: "müşteri yeniden sipariş verdi" kuralı uygulanmaz ve sipariş siteden okunamazsa hata çağırana iletilir.
    /// </param>
    /// <returns>Kaydın son hâli; kayıt gönderilebilir durumda değilse (başkası aldı) null.</returns>
    public async Task<CartReminderMessage?> SendAsync(Guid messageId, CartReminderTarget target, bool isManual, CancellationToken cancellationToken)
    {
        if (!await TryClaimAsync(messageId, isManual, cancellationToken))
            return null;

        var message = await messageRepository.GetSingleAsync(m => m.Id == messageId);
        try
        {
            if (!await PrepareAsync(message, target, isManual, cancellationToken))
                return message;
        }
        catch (Exception ex)
        {
            // SMS'e geçilmedi: kayıt yeniden beklemeye döner, siparişin hatırlatma hakkı kaybolmaz.
            await ReleaseAsync(message);
            if (isManual || ex is OperationCanceledException)
                throw;

            logger.LogWarning(ex, "Sepet Hatırlatma: sipariş siteden kontrol edilemedi. CompanyId={CompanyId}, OrderNumber={OrderNumber}", target.CompanyId, message.OrderNumber);
            return message;
        }

        await DeliverAsync(message, target);
        return message;
    }

    /// <summary>Kaydı tek sorguyla ayırır; durumu bu arada değiştiyse ayıramaz.</summary>
    private async Task<bool> TryClaimAsync(Guid messageId, bool isManual, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var claimed = await messageRepository
            .GetWhere(m => m.Id == messageId
                           && (m.StatusCode == Statuses.Waiting
                               || (m.StatusCode == Statuses.Failed && m.ReasonCode != Reasons.ResultUnknown)
                               || (isManual && m.StatusCode == Statuses.Skipped)), tracking: false)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(m => m.StatusCode, Statuses.Sending)
                    .SetProperty(m => m.UpdatedDate, now),
                cancellationToken);
        return claimed > 0;
    }

    /// <summary>Siparişi siteden yeniden okuyup denetler, çeki açar ve SMS metnini yazar; SMS gitmeyecekse nedeni yazıp false döner.</summary>
    private async Task<bool> PrepareAsync(CartReminderMessage message, CartReminderTarget target, bool isManual, CancellationToken cancellationToken)
    {
        var source = sourceResolver.GetSource(target.SourceProviderCode);
        var order = await source.GetOrderAsync(target.CompanyId, message.OrderNumber, cancellationToken);
        var phone = CartReminderPhoneNumber.Normalize(order?.PhoneNumber);

        if (await FindSkipReasonAsync(source, target, order, phone, isManual, cancellationToken) is { } reason)
        {
            message.PhoneNumber = phone ?? message.PhoneNumber;
            await FinishAsync(message, Statuses.Skipped, reason, CartReminderReasonTexts.Of(reason));
            return false;
        }

        message.PhoneNumber = phone;
        message.DisplayNumber = CartReminderText.Fit(order!.DisplayNumber, 100) ?? message.DisplayNumber;
        message.CustomerCode = order.CustomerCode;
        message.CustomerName = CartReminderText.Fit(order.CustomerName, 200) ?? message.CustomerName;
        message.OrderAmount = order.OrderAmount ?? message.OrderAmount;
        message.CurrencyCode = CartReminderText.Fit(order.CurrencyCode, 10) ?? message.CurrencyCode;
        message.SmsProviderCode = target.SmsProviderCode;

        var brandName = await referenceRepository.GetCompanyNameAsync(target.CompanyId, cancellationToken);
        var storeUrl = target.StoreUrl ?? await source.GetSiteUrlAsync(target.CompanyId, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var voucher = await GetOrIssueVoucherAsync(message, target);
        message.Message = CartReminderMessageRenderer.Render(
            voucher is null ? target.Template : target.VoucherTemplate,
            new CartReminderRenderValues(
                message.CustomerName, source.HasOrderNumber ? message.DisplayNumber : null, message.OrderDate, message.OrderAmount, message.CurrencyCode,
                brandName, order.PaymentUrl, storeUrl, voucher));
        message.UpdatedDate = DateTime.UtcNow;
        await messageRepository.SaveChangesAsync();
        return true;
    }

    /// <summary>SMS gitmemesi için neden; gidecekse null.</summary>
    private static async Task<string?> FindSkipReasonAsync(
        ICartReminderOrderSource source, CartReminderTarget target, CartReminderSourceOrder? order, string? phone, bool isManual, CancellationToken cancellationToken)
    {
        if (order is null)
            return Reasons.OrderNotFound;
        if (CartReminderReasonTexts.ReasonOf(order.PaymentState) is { } paymentReason)
            return paymentReason;
        if (phone is null)
            return Reasons.PhoneMissing;
        if (target.RequiresSmsPermission && !await source.HasSmsPermissionAsync(target.CompanyId, order, cancellationToken))
            return Reasons.NoPermission;
        return !isManual && await source.HasLaterOrderAsync(target.CompanyId, order, cancellationToken) ? Reasons.OrderedAgain : null;
    }

    /// <summary>
    /// Kayda daha önce açılmış çek varsa o kullanılır (yeniden denemede ikinci çek açılmaz). Açılamazsa nedeni kayda yazılır ve SMS
    /// çeksiz metinle gider. Çekin kodu kaydedilmeden kesilmesin diye iptal isteği dinlenmez.
    /// </summary>
    private async Task<CartReminderVoucherValues?> GetOrIssueVoucherAsync(CartReminderMessage message, CartReminderTarget target)
    {
        if (message is { VoucherCode: { } existingCode, VoucherDiscountType: { } type, VoucherDiscountValue: { } value, VoucherEndDate: { } end })
            return new CartReminderVoucherValues(existingCode, type, value, message.VoucherMinimumAmount ?? 0, end);

        var entity = await voucherRepository.GetWhere(v => v.CompanyId == target.CompanyId, tracking: false).FirstOrDefaultAsync();
        if (entity is not { IsEnabled: true } || message.VoucherError is not null)
            return null;

        var setting = CartReminderVoucherMapper.ToResponse(entity);
        var endDate = CartReminderMessageRenderer.VoucherEndDate(setting.ValidDays);
        try
        {
            message.VoucherCode = await sourceResolver.GetVoucherProvider(target.SourceProviderCode).IssueAsync(
                target.CompanyId, new CartReminderVoucherIssue(message.CustomerCode, message.CustomerName, endDate, setting), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sepet Hatırlatma: hediye çeki açılamadı, SMS çeksiz gidecek. CompanyId={CompanyId}, OrderNumber={OrderNumber}", target.CompanyId, message.OrderNumber);
            message.VoucherError = CartReminderText.Fit(
                ex is AppException ? ex.Message : "Hediye çeki e-ticaret sitesinde açılamadı.", MaxReasonLength);
            return null;
        }

        message.VoucherDiscountType = setting.DiscountType;
        message.VoucherDiscountValue = setting.DiscountValue;
        message.VoucherMinimumAmount = setting.MinimumAmount;
        message.VoucherEndDate = endDate;
        return new CartReminderVoucherValues(message.VoucherCode, setting.DiscountType, setting.DiscountValue, setting.MinimumAmount, endDate);
    }

    /// <summary>SMS'i gönderir ve sonucu yazar. Yarıda kesilip sonucu belirsiz kalmasın diye iptal isteği dinlenmez.</summary>
    private async Task DeliverAsync(CartReminderMessage message, CartReminderTarget target)
    {
        message.TryCount++;
        message.LastTryDate = DateTime.UtcNow;

        SmsSendResult result;
        try
        {
            result = await smsSender.SendSmsAsync(
                target.CompanyId, AppCodes.CartReminder, message.PhoneNumber!, message.Message!, target.SmsProviderCode, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sepet Hatırlatma: SMS gönderiminde hata. CompanyId={CompanyId}, OrderNumber={OrderNumber}", target.CompanyId, message.OrderNumber);
            result = new SmsSendResult(false, null, SmsNoAnswerErrorCode, ex.Message);
        }

        if (result.IsSuccess)
        {
            message.SentDate = DateTime.UtcNow;
            message.ProviderMessageId = CartReminderText.Fit(result.ProviderMessageId, 100);
            await FinishAsync(message, Statuses.Sent, null, null);
        }
        else if (result.ErrorCode == SmsNoAnswerErrorCode)
        {
            await FinishAsync(message, Statuses.Failed, Reasons.ResultUnknown, CartReminderReasonTexts.Of(Reasons.ResultUnknown));
        }
        else
        {
            await FinishAsync(message, Statuses.Failed, result.ErrorCode, result.ErrorMessage ?? "SMS firması SMS'i kabul etmedi.");
        }
    }

    private Task ReleaseAsync(CartReminderMessage message)
    {
        message.SendAfterDate = DateTime.UtcNow.AddMinutes(SourceRetryMinutes);
        return FinishAsync(message, Statuses.Waiting, Reasons.SourceUnavailable, CartReminderReasonTexts.Of(Reasons.SourceUnavailable));
    }

    private Task FinishAsync(CartReminderMessage message, byte statusCode, string? reasonCode, string? reasonMessage)
    {
        message.StatusCode = statusCode;
        message.ReasonCode = CartReminderText.Fit(reasonCode, 50);
        message.ReasonMessage = CartReminderText.Fit(reasonMessage, MaxReasonLength);
        message.UpdatedDate = DateTime.UtcNow;
        return messageRepository.SaveChangesAsync();
    }
}
