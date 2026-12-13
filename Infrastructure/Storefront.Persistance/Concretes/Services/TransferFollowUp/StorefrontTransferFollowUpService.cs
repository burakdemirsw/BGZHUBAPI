using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Checkout;
using Statuses = Storefront.Domain.Constants.StorefrontCodes.TransferFollowUpStatuses;

namespace Storefront.Persistance.Concretes.Services.TransferFollowUp;

/// <inheritdoc />
public class StorefrontTransferFollowUpService(
    IStorefrontRepository<StorefrontTransferFollowUp> followUpRepository,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontRepository<StorefrontCustomerSource> customerSourceRepository,
    ISubscriptionServiceGate subscriptionGate,
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontTransferMessenger messenger,
    ILogger<StorefrontTransferFollowUpService> logger) : IStorefrontTransferFollowUpService
{
    private const int MaxPerRun = 50;
    private const int MaxErrorMessageLength = 500;
    /// <summary>Bu kadar günde onaylanmayan ödeme beklenmez; mağaza siparişi büyük olasılıkla iptal etmiştir.</summary>
    private static readonly TimeSpan WaitingPeriod = TimeSpan.FromDays(14);
    /// <summary>Sitenin bildirimi ulaşmasa da siparişe bu aralıkla bakılır; ilk günlerden sonra seyrekleşir.</summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan LateCheckInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan LateAfter = TimeSpan.FromDays(3);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(15);

    /// <inheritdoc />
    public async Task StartAsync(StorefrontWidget widget, StorefrontOrder order)
    {
        if (!widget.IsTransferFollowUpEnabled
            || order.PaymentMethodCode != StorefrontCodes.PaymentMethods.BankTransfer
            || string.IsNullOrWhiteSpace(order.ExternalOrderId))
            return;

        var now = DateTime.UtcNow;
        var followUp = new StorefrontTransferFollowUp
        {
            Id = Guid.NewGuid(),
            CompanyId = order.CompanyId,
            CompanyExtensionId = order.CompanyExtensionId,
            OrderId = order.Id,
            SessionId = order.SessionId,
            StatusCode = Statuses.Waiting,
            NextCheckDate = now + CheckInterval,
            ExpireDate = now + WaitingPeriod,
            CreatedDate = now,
            UpdatedDate = now,
        };
        try
        {
            await followUpRepository.AddAsync(followUp);
            await followUpRepository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Havale takibi açılamadı: OrderId={OrderId}", order.Id);
            // Kaydedilemeyen takip bağlamda kalmasın; aynı istekte sohbete yazılacak sipariş sonucunu da düşürür.
            followUpRepository.Remove(followUp);
        }
    }

    /// <inheritdoc />
    public async Task<int> RequestCheckAsync(StorefrontTransferNotice notice, CancellationToken cancellationToken = default)
    {
        var orders = orderRepository.GetWhere(o => o.CompanyExtensionId == notice.CompanyExtensionId, tracking: false);
        if (notice.ExternalOrderNumber is { } number)
        {
            orders = orders.Where(o => o.ExternalOrderNumber == number);
        }
        else if (notice.ExternalOrderId is { } orderId)
        {
            orders = orders.Where(o => o.ExternalOrderId == orderId);
        }
        else if (notice.ExternalCustomerId is { } customerId)
        {
            var customers = customerSourceRepository
                .GetWhere(s => s.CompanyExtensionId == notice.CompanyExtensionId && s.ExternalCustomerId == customerId, tracking: false)
                .Select(s => s.CustomerId);
            orders = orders.Where(o => customers.Contains(o.CustomerId));
        }
        else
        {
            return 0;
        }

        var orderIds = orders.Select(o => o.Id);
        var now = DateTime.UtcNow;
        DateTime? noticeDate = notice.IsTransferNotice ? now : null;
        return await followUpRepository
            .GetWhere(f => f.CompanyId == notice.CompanyId && f.StatusCode == Statuses.Waiting && orderIds.Contains(f.OrderId), tracking: false)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.NextCheckDate, now)
                .SetProperty(f => f.TransferNoticeDate, f => f.TransferNoticeDate ?? noticeDate)
                .SetProperty(f => f.UpdatedDate, now), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDueAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await followUpRepository
            .GetWhere(f => f.StatusCode == Statuses.Waiting && f.ExpireDate <= now, tracking: false)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.StatusCode, Statuses.Closed)
                .SetProperty(f => f.ErrorMessage, "Süresi doldu, ödeme onayı gelmedi.")
                .SetProperty(f => f.UpdatedDate, now), cancellationToken);

        var stopped = (await subscriptionGate.GetStoppedCompanyIdsAsync(AppCodes.StorefrontAssistant, cancellationToken)).ToList();
        var widgets = widgetRepository.GetWhere(w => w.IsActive && w.IsTransferFollowUpEnabled, tracking: false);
        return await followUpRepository
            .GetWhere(f => f.StatusCode == Statuses.Waiting && f.NextCheckDate <= now && !stopped.Contains(f.CompanyId)
                && widgets.Any(w => w.CompanyId == f.CompanyId && w.CompanyExtensionId == f.CompanyExtensionId), tracking: false)
            .OrderBy(f => f.NextCheckDate)
            .Select(f => f.Id)
            .Take(MaxPerRun)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> CheckAsync(Guid followUpId, bool canRemind, CancellationToken cancellationToken = default)
    {
        var followUp = await followUpRepository.GetWhere(f => f.Id == followUpId).FirstOrDefaultAsync(cancellationToken);
        if (followUp is not { StatusCode: Statuses.Waiting })
            return false;

        var order = await orderRepository.GetWhere(o => o.Id == followUp.OrderId, tracking: false).FirstAsync(cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == followUp.CompanyId && w.CompanyExtensionId == followUp.CompanyExtensionId, tracking: false)
            .FirstAsync(cancellationToken);

        var now = DateTime.UtcNow;
        StorefrontGatewayOrderState? state;
        try
        {
            var gateway = await gatewayResolver.ResolveAsync(followUp.CompanyExtensionId, cancellationToken);
            state = await gateway.GetOrderStateAsync(followUp.CompanyId, order.ExternalOrderId!, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Havale takibi için sipariş okunamadı, yeniden denenecek: OrderId={OrderId}", order.Id);
            followUp.ErrorMessage = ex.Message.Length > MaxErrorMessageLength ? ex.Message[..MaxErrorMessageLength] : ex.Message;
            followUp.NextCheckDate = now + RetryDelay;
            await SaveAsync(followUp, now);
            return false;
        }

        followUp.ErrorMessage = null;
        followUp.NextCheckDate = now + (now - followUp.CreatedDate > LateAfter ? LateCheckInterval : CheckInterval);
        switch (state)
        {
            case { IsPaid: true }:
                followUp.StatusCode = Statuses.Paid;
                followUp.PaidDate = now;
                followUp.UpdatedDate = now;
                // Mesaj ve takibin durumu birlikte kaydedilir; aynı mesaj ikinci kez yazılmaz.
                await messenger.SendPaidAsync(widget, order, cancellationToken);
                return true;

            case { IsClosed: true }:
                followUp.StatusCode = Statuses.Closed;
                followUp.ErrorMessage = "Sipariş iptal ya da iade edildi.";
                await SaveAsync(followUp, now);
                return false;

            case { IsAwaitingPayment: true } when canRemind && IsReminderDue(followUp, order, widget, now):
                followUp.ReminderDate = now;
                followUp.UpdatedDate = now;
                await messenger.SendReminderAsync(widget, order, cancellationToken);
                return true;

            default:
                // Sitede bulunamayan sipariş (null) de beklemeye devam eder; süresi dolunca kapanır.
                await SaveAsync(followUp, now);
                return false;
        }
    }

    /// <summary>Hatırlatma bir kez gider; müşteri sitede havale bildirimi yaptıysa hiç gitmez.</summary>
    private static bool IsReminderDue(StorefrontTransferFollowUp followUp, StorefrontOrder order, StorefrontWidget widget, DateTime now)
        => followUp.ReminderDate is null
            && followUp.TransferNoticeDate is null
            && now >= (order.SentDate ?? followUp.CreatedDate).AddHours(widget.TransferReminderHours);

    private Task SaveAsync(StorefrontTransferFollowUp followUp, DateTime now)
    {
        followUp.UpdatedDate = now;
        return followUpRepository.SaveChangesAsync();
    }
}
