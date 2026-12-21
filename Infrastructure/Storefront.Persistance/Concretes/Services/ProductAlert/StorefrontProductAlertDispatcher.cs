using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Sms;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>
/// Ürün haberlerinin ortak gönderimi: haberi bir kez gönderir (numaralı kayda SMS, adresli kayda e-posta), sonucunu kayda yazar,
/// başarısız olanı yeniden denenmek üzere bekletir. Haberin ne zaman doğduğunu (stok, fiyat) çağıran servis belirler.
/// </summary>
public class StorefrontProductAlertDispatcher<TAlert>(
    IStorefrontRepository<TAlert> alertRepository,
    IStorefrontReferenceRepository referenceRepository,
    StorefrontSmsSender smsSender,
    IMailSettingService mailSettingService,
    ILogger<StorefrontProductAlertDispatcher<TAlert>> logger) where TAlert : StorefrontProductAlert
{
    private const int MaxTryCount = 3;
    private const int MaxErrorMessageLength = 500;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);
    /// <summary>Bu kadar süredir "gönderiliyor" kalan kaydın sonucu bilinmez (API kapandı); haber iki kez gitmesin diye yeniden denenmez.</summary>
    private static readonly TimeSpan SendingTimeout = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MailTimeout = TimeSpan.FromSeconds(45);

    /// <summary>Süresi dolan bekleyişleri ve sonucu bilinmeyen gönderimleri kapatır.</summary>
    public async Task CloseOldAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await alertRepository
            .GetWhere(a => a.StatusCode == Statuses.Waiting && a.ExpireDate <= now, tracking: false)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.StatusCode, Statuses.Expired).SetProperty(a => a.UpdatedDate, now), cancellationToken);

        var sendingLimit = now - SendingTimeout;
        await alertRepository
            .GetWhere(a => a.StatusCode == Statuses.Sending && a.UpdatedDate <= sendingLimit, tracking: false)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.StatusCode, Statuses.Failed)
                .SetProperty(a => a.ErrorMessage, "Gönderimin sonucu bilinmiyor.")
                .SetProperty(a => a.UpdatedDate, now), cancellationToken);
    }

    /// <summary>
    /// Mağazanın seçtiği SMS terminalinin sağlayıcı kodu; terminal seçilmemiş ya da kapalıysa null (SMS'li kayıtlar bekler, e-postalılar
    /// gider).
    /// </summary>
    public async Task<string?> FindProviderCodeAsync(StorefrontWidget widget, CancellationToken cancellationToken)
    {
        if (widget.StockAlertSmsCompanyExtensionId is not { } terminalId)
            return null;

        var terminal = await referenceRepository.GetEnabledExtensionAsync(terminalId, cancellationToken);
        if (terminal is not null)
            return ExtensionCodeNormalizer.Normalize(terminal.Code);

        logger.LogWarning("Ürün haberi SMS ile gönderilemiyor: seçilen SMS terminali kapalı. Widget={WidgetId}", widget.Id);
        return null;
    }

    /// <summary>
    /// Kayıtlardan SMS'i gidemeyenleri (terminal yok ya da kapalı) bir süre sonraya bırakır ve kalanları döner: e-postalılar her
    /// zaman, numaralılar terminal varken gider.
    /// </summary>
    public async Task<List<TAlert>> HoldUnsendableAsync(List<TAlert> alerts, string? providerCode, CancellationToken cancellationToken)
    {
        if (providerCode is not null)
            return alerts;

        var held = alerts.Where(a => a.Email is null).ToList();
        if (held.Count > 0)
        {
            var ids = held.Select(a => a.Id).ToList();
            var now = DateTime.UtcNow;
            var nextTry = now + RetryDelay;
            await alertRepository
                .GetWhere(a => ids.Contains(a.Id) && a.StatusCode == Statuses.Waiting, tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.NextTryDate, nextTry).SetProperty(a => a.UpdatedDate, now), cancellationToken);
        }

        return alerts.Except(held).ToList();
    }

    /// <summary>
    /// Aynı kişinin (aynı numara ya da adres) kayıtları için tek haber gönderir; gönderildiyse true. Metin yalnız üstlenilen kayıtlara
    /// göre yazılır: ürün bildirimi ile tamamlama turu ya da zamanlanmış iş aynı anda çalışırsa bir kaydı yalnız biri gönderir.
    /// </summary>
    /// <param name="smsType">StorefrontCodes.SmsTypes; SMS raporda bu türle görünür.</param>
    /// <param name="providerCode">SMS terminalinin sağlayıcı kodu; numaralı kayıtta zorunludur (bkz. <see cref="HoldUnsendableAsync"/>).</param>
    public async Task<bool> SendAsync(
        StorefrontWidget widget, string smsType, IReadOnlyList<TAlert> waiting, Func<IReadOnlyList<TAlert>, StorefrontProductAlertMessage> buildMessage,
        string? providerCode, CancellationToken cancellationToken)
    {
        // Gönderimden önce yazılır: API gönderim sırasında kapanırsa aynı haber ikinci kez gitmez.
        var alerts = await ClaimAsync(waiting, cancellationToken);
        if (alerts.Count == 0)
            return false;

        var message = buildMessage(alerts);
        var error = alerts[0].Email is { } email
            ? await SendMailAsync(email, message.Mail, cancellationToken)
            : await SendSmsAsync(widget, smsType, alerts[0], message.SmsText, providerCode, cancellationToken);
        if (error is null)
        {
            foreach (var alert in alerts)
            {
                alert.SentDate = DateTime.UtcNow;
                alert.ErrorMessage = null;
            }

            await SaveStatusAsync(alerts, Statuses.Sent);
            return true;
        }

        var tryCount = alerts.Max(a => a.TryCount) + 1;
        foreach (var alert in alerts)
        {
            alert.TryCount = tryCount;
            alert.NextTryDate = DateTime.UtcNow + RetryDelay;
            alert.ErrorMessage = error.Length > MaxErrorMessageLength ? error[..MaxErrorMessageLength] : error;
        }

        await SaveStatusAsync(alerts, tryCount >= MaxTryCount ? Statuses.Failed : Statuses.Waiting);
        return false;
    }

    /// <summary>Okunamayan ürünün bekleyen kayıtlarını bir süre sonraya bırakır.</summary>
    public Task PostponeAsync(Guid companyExtensionId, string productId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var nextTry = now + RetryDelay;
        return alertRepository
            .GetWhere(a => a.CompanyExtensionId == companyExtensionId && a.ExternalProductId == productId && a.StatusCode == Statuses.Waiting, tracking: false)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.NextTryDate, nextTry).SetProperty(a => a.UpdatedDate, now), cancellationToken);
    }

    /// <summary>SMS'i gönderir; hata varsa metni, gittiyse null döner.</summary>
    private async Task<string?> SendSmsAsync(
        StorefrontWidget widget, string smsType, TAlert alert, string text, string? providerCode, CancellationToken cancellationToken)
    {
        if (providerCode is null || alert.Phone is null)
            return "SMS terminali seçilmemiş ya da kapalı.";

        var result = await smsSender.SendAsync(
            new StorefrontSms(widget.CompanyId, alert.SessionId, smsType, alert.Phone, text, providerCode), cancellationToken);
        return result.IsSuccess ? null : result.ErrorMessage ?? result.ErrorCode ?? "SMS gönderilemedi.";
    }

    /// <summary>
    /// E-postayı platformun varsayılan mail hesabından, sitenin adıyla gönderir; hata varsa metni, gittiyse null döner. Adres kişisel
    /// veridir, loga yazılmaz.
    /// </summary>
    private async Task<string?> SendMailAsync(string email, StorefrontProductAlertMail mail, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(MailTimeout);
        try
        {
            var result = await mailSettingService.SendFromDefaultAsync(
                new OutgoingMail(email, mail.Subject, mail.ToHtml(), mail.SenderName), timeout.Token);
            if (result.IsSent)
                return null;

            logger.LogWarning("Ürün haberi e-postası gönderilemedi: {Message}", result.Message);
            return string.IsNullOrWhiteSpace(result.Message) ? "E-posta gönderilemedi." : result.Message;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Ürün haberi e-postası {Seconds} saniyede gönderilemedi.", MailTimeout.TotalSeconds);
            return "E-posta gönderilirken süre doldu.";
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException or AppException)
        {
            logger.LogWarning(ex, "Ürün haberi e-postası gönderilemedi.");
            return ex is AppException app ? app.Message : "E-posta gönderilemedi.";
        }
    }

    /// <summary>Hâlâ bekleyen kayıtları "gönderiliyor" yapar ve yalnız onları döner.</summary>
    private async Task<IReadOnlyList<TAlert>> ClaimAsync(IReadOnlyList<TAlert> waiting, CancellationToken cancellationToken)
    {
        var claimed = new List<TAlert>(waiting.Count);
        foreach (var alert in waiting)
        {
            var now = DateTime.UtcNow;
            var updated = await alertRepository
                .GetWhere(a => a.Id == alert.Id && a.StatusCode == Statuses.Waiting, tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.StatusCode, Statuses.Sending).SetProperty(a => a.UpdatedDate, now), cancellationToken);
            if (updated > 0)
                claimed.Add(alert);
        }

        // İzlenen kayıt da "gönderiliyor" olur; yoksa başarısız gönderimden sonra "bekliyor"a dönüş değişiklik sayılmaz, yazılmaz.
        await SaveStatusAsync(claimed, Statuses.Sending);
        return claimed;
    }

    private async Task SaveStatusAsync(IReadOnlyList<TAlert> alerts, byte statusCode)
    {
        foreach (var alert in alerts)
        {
            alert.StatusCode = statusCode;
            alert.UpdatedDate = DateTime.UtcNow;
        }

        await alertRepository.SaveChangesAsync();
    }
}
