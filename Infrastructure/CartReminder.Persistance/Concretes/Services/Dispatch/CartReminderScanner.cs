using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Reasons = CartReminder.Domain.Constants.CartReminderCodes.Reasons;
using Statuses = CartReminder.Domain.Constants.CartReminderCodes.MessageStatuses;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>
/// Bekleme süresi dolan ödemesiz siparişleri siteden okur ve her biri için bir hatırlatma kaydı açar. Kaydı olan siparişe ikinci
/// kayıt açılmaz.
/// </summary>
public sealed class CartReminderScanner(
    ICartReminderRepository<CartReminderMessage> messageRepository,
    ICartReminderRepository<CartReminderSyncState> stateRepository,
    CartReminderSourceResolver sourceResolver,
    ICartReminderPushNotifier pushNotifier,
    ILogger<CartReminderScanner> logger)
{
    /// <summary>Sitenin saati geride kalırsa ya da sipariş geç görünürse kaçmasın diye önceki taramanın üzerine binilen süre (dk).</summary>
    private const int OverlapMinutes = 10;

    private const int MaxErrorLength = 1000;

    public async Task ScanAsync(CartReminderTarget target, CartReminderJobOptions options, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var state = await GetOrAddStateAsync(target, now, cancellationToken);
        var wasFailing = state.LastRunStatus == CartReminderCodes.SyncStatuses.Failed;

        // Aralığın sonu bekleme süresi dolan en yeni sipariştir; uzun kesintide birikenlere topluca SMS gitmesin diye başı sınırlıdır.
        var end = now.AddMinutes(-target.DelayMinutes);
        var start = Latest(state.LastScannedDate?.AddMinutes(-OverlapMinutes), target.ActivatedDate, end.AddHours(-options.CatchUpHours));

        try
        {
            if (start < end)
            {
                var orders = await sourceResolver.GetSource(target.SourceProviderCode)
                    .GetUnpaidOrdersAsync(target.CompanyId, start, end, cancellationToken);
                await AddMessagesAsync(target, orders, now, cancellationToken);
                // Bekleme süresi uzatılırsa aralığın sonu geriye gelir; bakılan yere yeniden dönülmez.
                state.LastScannedDate = Latest(state.LastScannedDate, end);
            }

            state.LastRunStatus = CartReminderCodes.SyncStatuses.Succeeded;
            state.LastErrorMessage = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sepet Hatırlatma: ödemesiz siparişler siteden okunamadı. CompanyId={CompanyId}", target.CompanyId);
            state.LastRunStatus = CartReminderCodes.SyncStatuses.Failed;
            state.LastErrorMessage = CartReminderText.Fit(ex is AppException ? ex.Message : "E-ticaret sitesinden siparişler okunamadı.", MaxErrorLength);
        }

        state.LastRunDate = now;
        state.UpdatedDate = now;
        await stateRepository.SaveChangesAsync();

        // Tek seferlik kesinti bir sonraki turda düzelir; üst üste ikinci hatada haber verilir.
        if (wasFailing && state.LastRunStatus == CartReminderCodes.SyncStatuses.Failed)
            await pushNotifier.NotifyFailedAsync(target, $"E-ticaret sitenizden siparişler okunamıyor: {state.LastErrorMessage}", cancellationToken);
    }

    private async Task AddMessagesAsync(
        CartReminderTarget target, IReadOnlyList<CartReminderSourceOrder> orders, DateTime now, CancellationToken cancellationToken)
    {
        if (orders.Count == 0)
            return;

        var orderNumbers = orders.Select(o => o.OrderNumber).ToList();
        var knownNumbers = (await messageRepository
                .GetWhere(m => m.SourceCompanyExtensionId == target.SourceCompanyExtensionId && orderNumbers.Contains(m.OrderNumber), tracking: false)
                .Select(m => m.OrderNumber)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var recentPhones = await GetRecentPhonesAsync(target, orders, now, cancellationToken);
        var sendAfter = CartReminderTime.NextSendUtc(target.SendHours, now);

        // En yeni sipariş önce gelir: müşteri ödemeyi birkaç kez denediyse hatırlatma son siparişi için gider.
        var messages = new List<CartReminderMessage>();
        foreach (var order in orders.Where(o => knownNumbers.Add(o.OrderNumber)))
        {
            var message = CartReminderMessageFactory.Create(target, order, sendAfter, now);
            if (FindSkipReason(target, order, message.PhoneNumber, recentPhones) is { } reason)
            {
                message.StatusCode = Statuses.Skipped;
                message.ReasonCode = reason;
                message.ReasonMessage = CartReminderReasonTexts.Of(reason);
            }
            else if (target.PhoneCooldownDays > 0)
            {
                recentPhones.Add(message.PhoneNumber!);
            }

            messages.Add(message);
        }

        await messageRepository.AddRangeAsync(messages);
    }

    private static string? FindSkipReason(CartReminderTarget target, CartReminderSourceOrder order, string? phone, HashSet<string> recentPhones)
    {
        if (phone is null)
            return Reasons.PhoneMissing;
        if (target.MinimumOrderAmount > 0 && (order.OrderAmount ?? 0) < target.MinimumOrderAmount)
            return Reasons.BelowMinimum;
        return recentPhones.Contains(phone) ? Reasons.Cooldown : null;
    }

    /// <summary>Tekrar süresi içinde hatırlatma gitmiş ya da gitmek üzere olan numaralar.</summary>
    private async Task<HashSet<string>> GetRecentPhonesAsync(
        CartReminderTarget target, IReadOnlyList<CartReminderSourceOrder> orders, DateTime now, CancellationToken cancellationToken)
    {
        if (target.PhoneCooldownDays <= 0)
            return [];

        var phones = orders.Select(o => CartReminderPhoneNumber.Normalize(o.PhoneNumber)).OfType<string>().Distinct().ToList();
        var since = now.AddDays(-target.PhoneCooldownDays);
        return (await messageRepository
                .GetWhere(m => m.CompanyId == target.CompanyId
                               && m.PhoneNumber != null && phones.Contains(m.PhoneNumber)
                               && (m.StatusCode == Statuses.Waiting
                                   || m.StatusCode == Statuses.Sending
                                   || (m.StatusCode == Statuses.Sent && m.SentDate >= since)), tracking: false)
                .Select(m => m.PhoneNumber!)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    private async Task<CartReminderSyncState> GetOrAddStateAsync(CartReminderTarget target, DateTime now, CancellationToken cancellationToken)
    {
        var sourceId = target.SourceCompanyExtensionId;
        var state = await stateRepository.GetWhere(s => s.SourceCompanyExtensionId == sourceId).FirstOrDefaultAsync(cancellationToken);
        if (state is not null)
            return state;

        state = new CartReminderSyncState
        {
            Id = Guid.NewGuid(),
            CompanyId = target.CompanyId,
            SourceCompanyExtensionId = sourceId,
            CreatedDate = now,
        };
        await stateRepository.AddAsync(state);
        return state;
    }

    private static DateTime Latest(params DateTime?[] dates) => dates.Max() ?? DateTime.MinValue;
}
