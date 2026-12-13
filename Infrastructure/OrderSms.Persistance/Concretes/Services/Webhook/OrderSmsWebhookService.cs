using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Persistance.Concretes.Services.Dispatch;
using EventStatuses = OrderSms.Domain.Constants.OrderSmsCodes.WebhookEventStatuses;

namespace OrderSms.Persistance.Concretes.Services.Webhook;

/// <inheritdoc />
public sealed class OrderSmsWebhookService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository,
    IOrderSmsRepository<OrderSmsWebhookEvent> webhookEventRepository,
    IOrderSmsWebhookQueue queue,
    OrderSmsCompanyDispatcher dispatcher,
    ISubscriptionServiceGate serviceGate,
    IOptions<OrderSmsDispatchOptions> options,
    ILogger<OrderSmsWebhookService> logger) : IOrderSmsWebhookService
{
    /// <inheritdoc />
    public async Task<OrderSmsWebhookAckResponse> AcceptAsync(OrderSmsWebhookNotice notice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);

        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == notice.CompanyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        // Aynı sitenin bildirimini başka uygulamalar da alır: E-Ticaret SMS'te bu site seçili değilse bildirim onun değildir.
        if (setting?.SourceCompanyExtensionId != notice.SourceCompanyExtensionId)
            return new OrderSmsWebhookAckResponse(false, "Bu site E-Ticaret SMS'te seçili değil.");

        // Sitenin bütün sipariş işlemleri (oluştu, kargoya verildi, adres değişti …) aynı adrese gelir; durumu olmayan
        // bildirim SMS'i ilgilendirmez. Yeni sipariş bildiriminde durum yoksa işlenirken siteden okunur.
        var orderNumber = Truncate(notice.OrderNumber, 100);
        var statusCode = Truncate(notice.StatusCode, 50);
        if (orderNumber is null || (statusCode is null && !notice.IsOrderCreated))
            return new OrderSmsWebhookAckResponse(false, "Bildirimde sipariş numarası ya da durumu yok.");

        var now = DateTime.UtcNow;
        var webhookEvent = new OrderSmsWebhookEvent
        {
            Id = notice.EventId,
            CompanyId = notice.CompanyId,
            SourceCompanyExtensionId = notice.SourceCompanyExtensionId,
            ProviderCode = notice.ProviderCode,
            OrderNumber = orderNumber,
            ExternalOrderId = Truncate(notice.OrderId, 50),
            ProviderStatusCode = statusCode ?? string.Empty,
            Payload = Truncate(notice.Payload, 2000),
            StatusCode = EventStatuses.Pending,
            CreatedDate = now,
            UpdatedDate = now,
        };

        // Kapalı uygulamaya gelen bildirim de kaydedilir: kurulumu yapan, bildirimin ulaştığını panelde görür.
        if (!setting.IsEnabled)
        {
            webhookEvent.StatusCode = EventStatuses.Skipped;
            webhookEvent.ResultMessage = "E-Ticaret SMS uygulaması kapalı; SMS gönderilmedi.";
            webhookEvent.ProcessedDate = now;
        }

        await webhookEventRepository.AddAsync(webhookEvent);
        await webhookEventRepository.SaveChangesAsync();

        if (webhookEvent.StatusCode == EventStatuses.Skipped)
            return new OrderSmsWebhookAckResponse(false, webhookEvent.ResultMessage!);

        queue.Enqueue(webhookEvent.Id);
        logger.LogDebug("E-Ticaret SMS bildirimi kuyruğa alındı. CompanyId={CompanyId}, OrderNumber={OrderNumber}", notice.CompanyId, orderNumber);
        return new OrderSmsWebhookAckResponse(true, "Bildirim alındı.");
    }

    /// <inheritdoc />
    public async Task ProcessAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        var webhookEvent = await webhookEventRepository
            .GetWhere(e => e.Id == eventId)
            .FirstOrDefaultAsync(cancellationToken);
        if (webhookEvent is null || webhookEvent.StatusCode != EventStatuses.Pending)
            return;

        var companyId = webhookEvent.CompanyId;
        // Bildirim bekletilmez: abonelik yenilenince birikmiş siparişlere toplu SMS gitmesin.
        if (await serviceGate.IsStoppedAsync(companyId, AppCodes.OrderSms, cancellationToken))
        {
            await SkipAsync(webhookEvent, "Aboneliğin süresi dolduğu için SMS gönderilmedi.");
            return;
        }

        var isEnabled = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.IsEnabled)
            .FirstOrDefaultAsync(cancellationToken);
        var target = isEnabled
            ? (await referenceRepository.GetDispatchTargetsAsync(companyId, cancellationToken)).FirstOrDefault()
            : null;

        if (target is null)
        {
            await SkipAsync(webhookEvent, "Uygulama kapalı ya da e-ticaret sitesi / SMS terminali şirkette kapalı; SMS gönderilmedi.");
            return;
        }

        await dispatcher.ProcessWebhookEventAsync(target, options.Value, webhookEvent, cancellationToken);
    }

    private async Task SkipAsync(OrderSmsWebhookEvent webhookEvent, string reason)
    {
        var now = DateTime.UtcNow;
        webhookEvent.StatusCode = EventStatuses.Skipped;
        webhookEvent.ResultMessage = reason;
        webhookEvent.ProcessedDate = now;
        webhookEvent.UpdatedDate = now;
        await webhookEventRepository.SaveChangesAsync();
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
