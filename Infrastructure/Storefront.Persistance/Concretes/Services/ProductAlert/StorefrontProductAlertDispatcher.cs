using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services;
using Extension.Application.Services.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.ProductAlertStatuses;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>
/// Ürün haberlerinin ortak gönderimi: SMS'i bir kez gönderir, sonucunu kayda yazar, başarısız olanı yeniden denenmek üzere
/// bekletir. Haberin ne zaman doğduğunu (stok, fiyat) çağıran servis belirler.
/// </summary>
public class StorefrontProductAlertDispatcher<TAlert>(
    IStorefrontRepository<TAlert> alertRepository,
    IStorefrontReferenceRepository referenceRepository,
    ISmsSenderService smsSender,
    ILogger<StorefrontProductAlertDispatcher<TAlert>> logger) where TAlert : StorefrontProductAlert
{
    private const int MaxTryCount = 3;
    private const int MaxErrorMessageLength = 500;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);
    /// <summary>Bu kadar süredir "gönderiliyor" kalan kaydın sonucu bilinmez (API kapandı); SMS iki kez gitmesin diye yeniden denenmez.</summary>
    private static readonly TimeSpan SendingTimeout = TimeSpan.FromMinutes(30);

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

    /// <summary>Mağazanın seçtiği SMS terminalinin sağlayıcı kodu; terminal seçilmemiş ya da kapalıysa null.</summary>
    public async Task<string?> FindProviderCodeAsync(StorefrontWidget widget, CancellationToken cancellationToken)
    {
        var terminal = widget.StockAlertSmsCompanyExtensionId is { } terminalId
            ? await referenceRepository.GetEnabledExtensionAsync(terminalId, cancellationToken)
            : null;
        if (terminal is not null)
            return ExtensionCodeNormalizer.Normalize(terminal.Code);

        logger.LogWarning("Ürün haberi gönderilemiyor: seçilen SMS terminali kapalı. Widget={WidgetId}", widget.Id);
        return null;
    }

    /// <summary>
    /// Aynı numaranın kayıtları için tek SMS gönderir; gönderildiyse true. Metin yalnız üstlenilen kayıtlara göre yazılır: ürün
    /// bildirimi ile tamamlama turu ya da zamanlanmış iş aynı anda çalışırsa bir kaydı yalnız biri gönderir.
    /// </summary>
    public async Task<bool> SendAsync(
        StorefrontWidget widget, IReadOnlyList<TAlert> waiting, Func<IReadOnlyList<TAlert>, string> buildMessage, string providerCode,
        CancellationToken cancellationToken)
    {
        // Gönderimden önce yazılır: API gönderim sırasında kapanırsa aynı SMS ikinci kez gitmez.
        var alerts = await ClaimAsync(waiting, cancellationToken);
        if (alerts.Count == 0)
            return false;

        var message = buildMessage(alerts);
        SmsSendResult result;
        try
        {
            result = await smsSender.SendSmsAsync(
                widget.CompanyId, AppCodes.StorefrontAssistant, "0" + alerts[0].Phone, message, providerCode, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Ürün haberi SMS'i gönderilemedi. Widget={WidgetId}, Product={ProductId}", widget.Id, alerts[0].ExternalProductId);
            result = new SmsSendResult(false, null, null, "SMS terminaline ulaşılamadı.");
        }

        if (result.IsSuccess)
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
        var error = result.ErrorMessage ?? result.ErrorCode;
        foreach (var alert in alerts)
        {
            alert.TryCount = tryCount;
            alert.NextTryDate = DateTime.UtcNow + RetryDelay;
            alert.ErrorMessage = error is { Length: > MaxErrorMessageLength } ? error[..MaxErrorMessageLength] : error;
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
