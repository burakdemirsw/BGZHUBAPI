using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// E-Ticaret SMS'in telefon bildirimleri. "Siteden sipariş okunamıyor" yalnız sorun başlarken gider (çağıran karar
/// verir); "SMS'ler gönderilemiyor" toplu gider ve aynı site için şirketin seçtiği saat aralığında bir kez gider (aralık
/// gönderim kaydına yazılan anahtarla izlenir); "sipariş durumu değişti" siparişin önceki bildiriminden farklı her durumda
/// gider. Aynı konunun sonraki bildirimi telefonda öncekinin yerine geçer. Hata
/// yalnız loglanır, gönderim turunu kesmez.
/// </summary>
public sealed class OrderSmsPushNotifier(
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IOrderSmsRepository<OrderSmsWebhookEvent> webhookEventRepository,
    IPushNotificationPublisher publisher,
    ILogger<OrderSmsPushNotifier> logger) : IOrderSmsPushNotifier
{
    /// <summary>SMS terminallerinin (Telsam, NetGSM) "ayar eksik / gönderici adı yok" hata kodu; yeniden denemekle düzelmez.</summary>
    private const string SmsSettingErrorCode = "SMS_SETTING";

    private const int DefaultIntervalHours = 3;

    /// <summary>Bildirimde gösterilen hata metninin en fazla uzunluğu.</summary>
    private const int MaxErrorLength = 90;

    /// <inheritdoc />
    public async Task NotifyStatusChangedAsync(
        OrderSmsDispatchTarget target,
        OrderSmsWebhookEvent webhookEvent,
        IReadOnlyDictionary<string, OrderSmsProviderStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!statuses.TryGetValue(webhookEvent.ProviderStatusCode.Trim(), out var status))
                return;

            var state = await publisher.GetTypeStateAsync(target.CompanyId, OrderSmsPushTypes.StatusChanged, cancellationToken);
            if (!state.IsEnabled)
                return;

            var sourceId = target.SourceCompanyExtensionId;
            var orderNumber = webhookEvent.OrderNumber;
            var receivedAt = webhookEvent.CreatedDate;
            var previousCode = (await webhookEventRepository
                .GetWhere(e => e.SourceCompanyExtensionId == sourceId && e.OrderNumber == orderNumber && e.CreatedDate < receivedAt
                               && e.ProviderStatusCode != string.Empty, tracking: false)
                .OrderByDescending(e => e.CreatedDate)
                .Select(e => e.ProviderStatusCode)
                .FirstOrDefaultAsync(cancellationToken))?.Trim();
            if (string.Equals(previousCode, status.StatusCode, StringComparison.OrdinalIgnoreCase))
                return;

            var previousName = previousCode is null ? null : statuses.GetValueOrDefault(previousCode)?.StatusName;
            await publisher.PublishAsync(new PushNotificationMessage(
                target.CompanyId,
                OrderSmsPushTypes.StatusChanged,
                $"Sipariş {orderNumber}: {status.StatusName}",
                previousName is null
                    ? $"Sitenizdeki siparişin durumu: {status.StatusName}."
                    : $"Sitenizdeki siparişin durumu değişti. Önceki durum: {previousName}.",
                $"{OrderSmsPushTypes.MessagesMenuUrl}?q={Uri.EscapeDataString(orderNumber)}",
                $"ordersms-status-{sourceId:N}-{orderNumber}"), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: sipariş durumu bildirimi gönderilemedi. EventId={EventId}", webhookEvent.Id);
        }
    }

    /// <inheritdoc />
    public async Task NotifySourceFailedAsync(OrderSmsDispatchTarget target, string? errorMessage, CancellationToken cancellationToken = default)
    {
        try
        {
            var detail = Shorten(errorMessage);
            await publisher.PublishAsync(new PushNotificationMessage(
                target.CompanyId,
                OrderSmsPushTypes.SourceFailed,
                "Siteden sipariş okunamıyor",
                "E-ticaret sitenizden siparişler okunamadığı için müşterilere SMS gitmiyor." + (detail is null ? "" : $" Hata: {detail}"),
                OrderSmsPushTypes.SettingsMenuUrl,
                $"ordersms-source-{target.SourceCompanyExtensionId:N}"), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: site okunamıyor bildirimi gönderilemedi. CompanyId={CompanyId}", target.CompanyId);
        }
    }

    /// <inheritdoc />
    public async Task NotifySendFailuresAsync(OrderSmsDispatchTarget target, DateTime runStartedAt, int maxTryCount, CancellationToken cancellationToken = default)
    {
        try
        {
            var sourceId = target.SourceCompanyExtensionId;
            var maxTry = Math.Max(maxTryCount, 1);

            // Turların çoğunda kesin başarısız kayıt yoktur; tek sorguyla çıkılır.
            if (!await FinalFailures(sourceId, maxTry, runStartedAt).AnyAsync(cancellationToken))
                return;

            var state = await publisher.GetTypeStateAsync(target.CompanyId, OrderSmsPushTypes.SendFailed, cancellationToken);
            if (!state.IsEnabled)
                return;

            // Aralık sabit dilimlerle izlenir: dilimde bildirim gittiyse sorun sürse de yenisi gitmez.
            var hours = Math.Clamp(state.ParameterValue ?? DefaultIntervalHours, 1, 24);
            var slot = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalHours / hours;
            var slotKey = $"ordersms-send-failed:{sourceId:N}:{hours}:{slot}";
            var published = await publisher.GetPublishedReferenceKeysAsync(target.CompanyId, OrderSmsPushTypes.SendFailed, [slotKey], cancellationToken);
            if (published.Count > 0)
                return;

            var slotStart = DateTime.UnixEpoch.AddHours(slot * hours);
            var failures = FinalFailures(sourceId, maxTry, slotStart);
            var count = await failures.CountAsync(cancellationToken);
            var last = await failures
                .OrderByDescending(m => m.LastTryDate)
                .Select(m => new { m.OrderNumber, m.ErrorCode, m.ErrorMessage })
                .FirstAsync(cancellationToken);
            var settingMissing = await failures.AnyAsync(m => m.ErrorCode == SmsSettingErrorCode, cancellationToken);

            var reason = settingMissing
                ? "SMS ayarı eksik ya da onaylı gönderici adı yok; SMS ayarlarınızı kontrol edin."
                : last.ErrorCode == OrderSmsCodes.ErrorCodes.SendException
                    ? $"SMS servisine ulaşılamadı; her SMS {maxTry} kez denendi."
                    : $"SMS sağlayıcısı kabul etmedi ({Shorten(last.ErrorMessage) ?? "hata bilgisi yok"}); her SMS {maxTry} kez denendi.";

            await publisher.PublishAsync(new PushNotificationMessage(
                target.CompanyId,
                OrderSmsPushTypes.SendFailed,
                $"{count} SMS gönderilemedi",
                $"{reason} Son sipariş: {last.OrderNumber}",
                $"{OrderSmsPushTypes.MessagesMenuUrl}?status={OrderSmsCodes.MessageStatuses.Failed}",
                $"ordersms-send-failed-{sourceId:N}",
                [slotKey]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: gönderilemeyen SMS bildirimi gönderilemedi. CompanyId={CompanyId}", target.CompanyId);
        }
    }

    /// <summary>
    /// Kesin başarısız kayıtlar: deneme hakkı biten ya da SMS ayarı eksik olan. Numara yok, takip numarası gelmedi ve metni
    /// kapalı durumlar SMS hatası sayılmaz.
    /// </summary>
    private IQueryable<OrderSmsMessage> FinalFailures(Guid sourceId, int maxTry, DateTime since) =>
        messageRepository.GetWhere(m => m.SourceCompanyExtensionId == sourceId
                                        && m.StatusCode == OrderSmsCodes.MessageStatuses.Failed
                                        && m.LastTryDate >= since
                                        && m.ErrorCode != OrderSmsCodes.ErrorCodes.PhoneMissing
                                        && m.ErrorCode != OrderSmsCodes.ErrorCodes.TrackingTimeout
                                        && m.ErrorCode != OrderSmsCodes.ErrorCodes.TemplateDisabled
                                        && m.ErrorCode != OrderSmsCodes.ErrorCodes.ChannelDisabled
                                        && (m.TryCount >= maxTry || m.ErrorCode == SmsSettingErrorCode), tracking: false);

    private static string? Shorten(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var text = value.Trim();
        return text.Length <= MaxErrorLength ? text : text[..(MaxErrorLength - 1)] + "…";
    }
}
