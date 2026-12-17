using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;
using Microsoft.EntityFrameworkCore;
using Reasons = CartReminder.Domain.Constants.CartReminderCodes.Reasons;
using Statuses = CartReminder.Domain.Constants.CartReminderCodes.MessageStatuses;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>Bir şirketin turu: siteyi tarar, geç kalan kayıtları kapatır, zamanı gelen SMS'leri gönderir.</summary>
public sealed class CartReminderCompanyRunner(
    ICartReminderRepository<CartReminderMessage> messageRepository,
    CartReminderScanner scanner,
    CartReminderSendRunner sendRunner,
    ICartReminderPushNotifier pushNotifier)
{
    /// <summary>Bu kadar saatten eski kayda artık SMS gitmez; müşteri için anlamı kalmaz.</summary>
    private const int MaxMessageAgeHours = 48;

    /// <summary>SMS terminalinin ayarı eksik ya da onaylı gönderici adı yok; yeniden denemekle düzelmez.</summary>
    private const string SmsSettingErrorCode = "SMS_SETTING";

    /// <returns>Gönderilen SMS sayısı.</returns>
    public async Task<int> RunAsync(CartReminderTarget target, CartReminderJobOptions options, CancellationToken cancellationToken)
    {
        await scanner.ScanAsync(target, options, cancellationToken);

        var oldest = DateTime.UtcNow.AddHours(-MaxMessageAgeHours);
        if (target.ActivatedDate > oldest)
            oldest = target.ActivatedDate.Value;
        await ExpireAsync(target, oldest, cancellationToken);

        if (!target.SendHours.IsOpen(CartReminderTime.UtcToTurkey(DateTime.UtcNow)))
            return 0;

        var sentCount = 0;
        var failures = new List<CartReminderMessage>();
        foreach (var messageId in await GetDueAsync(target, oldest, options, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var message = await sendRunner.SendAsync(messageId, target, isManual: false, cancellationToken);
            if (message?.StatusCode == Statuses.Sent)
                sentCount++;
            else if (message is not null && IsFinalFailure(message, options))
                failures.Add(message);
        }

        if (failures.Count > 0)
            await pushNotifier.NotifyFailedAsync(
                target, $"{failures.Count} hatırlatma SMS'i gönderilemedi: {failures[^1].ReasonMessage}", cancellationToken);
        return sentCount;
    }

    private Task<int> ExpireAsync(CartReminderTarget target, DateTime oldest, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var reasonMessage = CartReminderReasonTexts.Of(Reasons.Expired);
        return messageRepository
            .GetWhere(m => m.CompanyId == target.CompanyId && m.StatusCode == Statuses.Waiting && m.CreatedDate < oldest, tracking: false)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(m => m.StatusCode, Statuses.Skipped)
                    .SetProperty(m => m.ReasonCode, Reasons.Expired)
                    .SetProperty(m => m.ReasonMessage, reasonMessage)
                    .SetProperty(m => m.UpdatedDate, now),
                cancellationToken);
    }

    /// <summary>Zamanı gelen bekleyenler ve yeniden denenecek reddedilenler, en eskisi önce.</summary>
    private Task<List<Guid>> GetDueAsync(CartReminderTarget target, DateTime oldest, CartReminderJobOptions options, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var retryBefore = now.AddMinutes(-options.RetryDelayMinutes);
        return messageRepository
            .GetWhere(m => m.SourceCompanyExtensionId == target.SourceCompanyExtensionId
                           && m.CreatedDate >= oldest
                           && ((m.StatusCode == Statuses.Waiting && m.SendAfterDate <= now)
                               || (m.StatusCode == Statuses.Failed && m.ReasonCode != Reasons.ResultUnknown
                                   && m.TryCount < options.MaxTryCount && m.LastTryDate <= retryBefore)), tracking: false)
            .OrderBy(m => m.SendAfterDate)
            .Take(options.MaxMessagesPerRun)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
    }

    private static bool IsFinalFailure(CartReminderMessage message, CartReminderJobOptions options)
        => message.StatusCode == Statuses.Failed
           && (message.TryCount >= options.MaxTryCount || message.ReasonCode is Reasons.ResultUnknown or SmsSettingErrorCode);
}
