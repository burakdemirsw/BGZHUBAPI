using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;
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
    OrderSmsJobSettings jobSettings,
    ILogger<OrderSmsWebhookService> logger) : IOrderSmsWebhookService
{
    /// <inheritdoc />
    public async Task<OrderSmsWebhookAckResponse> ReceiveTicimaxAsync(TicimaxOrderWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userName = request.UserName?.Trim();
        if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(request.Password))
            throw OrderSmsErrors.WebhookUnauthorized;

        var setting = await settingRepository
            .GetWhere(s => s.WebhookUserName == userName, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        if (setting is null || !OrderSmsWebhookSecret.Verify(request.Password, setting.WebhookPasswordHash))
        {
            logger.LogWarning("E-Ticaret SMS: kullanıcı adı ya da şifresi hatalı bildirim reddedildi.");
            throw OrderSmsErrors.WebhookUnauthorized;
        }

        var orderNumber = Truncate(request.OrderNumber, 100);
        var statusCode = Truncate(request.StatusCode, 50);
        if (orderNumber is null || statusCode is null)
            throw OrderSmsErrors.WebhookPayloadInvalid;

        var now = DateTime.UtcNow;
        var webhookEvent = new OrderSmsWebhookEvent
        {
            Id = Guid.NewGuid(),
            CompanyId = setting.CompanyId,
            SourceCompanyExtensionId = setting.SourceCompanyExtensionId,
            ProviderCode = OrderSmsCodes.SourceProviders.Ticimax,
            OrderNumber = orderNumber,
            ExternalOrderId = Truncate(request.OrderId, 50),
            ProviderStatusCode = statusCode,
            Payload = Truncate(request.Payload, 2000),
            StatusCode = EventStatuses.Pending,
            CreatedDate = now,
            UpdatedDate = now,
        };

        // Kapalı uygulamaya gelen bildirim de kaydedilir: kurulumu yapan, bildirimin ulaştığını panelde görür.
        var skipReason = await GetSkipReasonAsync(setting, cancellationToken);
        if (skipReason is not null)
        {
            webhookEvent.StatusCode = EventStatuses.Skipped;
            webhookEvent.ResultMessage = skipReason;
            webhookEvent.ProcessedDate = now;
        }

        await webhookEventRepository.AddAsync(webhookEvent);
        await webhookEventRepository.SaveChangesAsync();

        if (skipReason is not null)
            return new OrderSmsWebhookAckResponse(false, skipReason);

        queue.Enqueue(webhookEvent.Id);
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

        // Arka plan servisi Sistem Yöneticisi'nin genel anahtarıdır: kapalıyken bildirim bekler, servis açılınca işlenir.
        if (!await jobSettings.IsJobEnabledAsync(cancellationToken))
            return;

        var companyId = webhookEvent.CompanyId;
        var isEnabled = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.IsEnabled)
            .FirstOrDefaultAsync(cancellationToken);
        var target = isEnabled
            ? (await referenceRepository.GetDispatchTargetsAsync(companyId, cancellationToken)).FirstOrDefault()
            : null;

        if (target is null)
        {
            var now = DateTime.UtcNow;
            webhookEvent.StatusCode = EventStatuses.Skipped;
            webhookEvent.ResultMessage = "Uygulama kapalı ya da e-ticaret sitesi / SMS terminali şirkette kapalı; SMS gönderilmedi.";
            webhookEvent.ProcessedDate = now;
            webhookEvent.UpdatedDate = now;
            await webhookEventRepository.SaveChangesAsync();
            return;
        }

        var options = await jobSettings.BindOrDefaultsAsync(cancellationToken);
        await dispatcher.ProcessWebhookEventAsync(target, options, webhookEvent, cancellationToken);
    }

    /// <summary>Bildirim neden işlenmeyecek; işlenecekse null.</summary>
    private async Task<string?> GetSkipReasonAsync(OrderSmsSetting setting, CancellationToken cancellationToken)
    {
        if (!setting.IsEnabled)
            return "E-Ticaret SMS uygulaması kapalı; SMS gönderilmedi.";

        if (setting.SourceCompanyExtensionId is not { } sourceId)
            return "Ayarlarda e-ticaret sitesi seçilmedi; SMS gönderilmedi.";

        var source = await referenceRepository.GetCompanyExtensionAsync(sourceId, cancellationToken);
        if (source is null || OrderSmsProviderCode.Normalize(source.Code) != OrderSmsCodes.SourceProviders.Ticimax)
            return "Ayarlarda seçili e-ticaret sitesi Ticimax değil; SMS gönderilmedi.";

        return null;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
