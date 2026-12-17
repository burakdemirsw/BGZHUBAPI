using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using CartReminder.Persistance.Concretes.Services.Common;
using Microsoft.Extensions.Logging;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <inheritdoc />
public sealed class CartReminderPushNotifier(
    IPushNotificationPublisher publisher,
    ILogger<CartReminderPushNotifier> logger) : ICartReminderPushNotifier
{
    internal const int DefaultIntervalHours = 6;

    private const int MaxBodyLength = 200;

    /// <inheritdoc />
    public async Task NotifyFailedAsync(CartReminderTarget target, string reason, CancellationToken cancellationToken = default)
    {
        try
        {
            var state = await publisher.GetTypeStateAsync(target.CompanyId, CartReminderPushTypes.Failed, cancellationToken);
            if (!state.IsEnabled)
                return;

            // Aralık sabit dilimlerle izlenir: dilimde bildirim gittiyse sorun sürse de yenisi gitmez.
            var hours = Math.Clamp(state.ParameterValue ?? DefaultIntervalHours, 1, 24);
            var slot = (long)(DateTime.UtcNow - DateTime.UnixEpoch).TotalHours / hours;
            var slotKey = $"cart-reminder-failed:{target.SourceCompanyExtensionId:N}:{hours}:{slot}";
            var published = await publisher.GetPublishedReferenceKeysAsync(
                target.CompanyId, CartReminderPushTypes.Failed, [slotKey], cancellationToken);
            if (published.Count > 0)
                return;

            await publisher.PublishAsync(new PushNotificationMessage(
                target.CompanyId,
                CartReminderPushTypes.Failed,
                "Sepet hatırlatmaları gönderilemiyor",
                CartReminderText.Fit(reason, MaxBodyLength),
                CartReminderPushTypes.MessagesMenuUrl,
                $"cart-reminder-failed-{target.SourceCompanyExtensionId:N}",
                [slotKey]), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sepet Hatırlatma: bildirim gönderilemedi. CompanyId={CompanyId}", target.CompanyId);
        }
    }
}
