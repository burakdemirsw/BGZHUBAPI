using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <inheritdoc />
public class StorefrontOrderCancelService(
    StorefrontOrderGatewayResolver gatewayResolver,
    IStorefrontRepository<StorefrontOrderCancellation> cancellationRepository,
    StorefrontOrderCancellationRecorder recorder,
    IStorefrontPushNotifier pushNotifier,
    ILogger<StorefrontOrderCancelService> logger) : IStorefrontOrderCancelService
{
    /// <summary>İptali süren siparişler: iki sekmeden aynı anda basılınca siteye iki kez yazılıp stok iki kez geri alınmasın.</summary>
    private static readonly ConcurrentDictionary<(Guid CompanyId, string OrderNumber), byte> InProgress = new();

    /// <inheritdoc />
    public async Task<StorefrontOrderCancelPolicy?> GetPolicyAsync(
        StorefrontWidget widget, CancellationToken cancellationToken = default, IReadOnlyCollection<string>? orderNumbers = null)
        => widget is { IsOrderStatusEnabled: true, IsOrderCancelEnabled: true }
            && await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is IStorefrontOrderCancelGateway gateway
                ? await PolicyOfAsync(widget, gateway, orderNumbers ?? [], cancellationToken)
                : null;

    /// <inheritdoc />
    public async Task<StorefrontOrderCancelOutcome> CancelAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontOrderCancelRequest request, CancellationToken cancellationToken = default)
    {
        if (!widget.IsOrderCancelEnabled || await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is not IStorefrontOrderCancelGateway gateway)
            throw StorefrontErrors.OrderCancelUnavailable;

        var key = (widget.CompanyId, request.OrderNumber);
        if (!InProgress.TryAdd(key, 0))
            throw StorefrontErrors.OrderCancelInProgress;

        try
        {
            var result = await CancelOnSiteAsync(widget, gateway, session, request, cancellationToken)
                ?? throw StorefrontErrors.OrderCancelUnavailable;
            // Kayıt, sıradaki istek bırakılmadan yazılır: talebi yalnız kayıttan bilinen platformda aynı talep iki kez açılmasın.
            if (result.IsChanged)
            {
                await recorder.RecordAsync(session, request, result);
                await NotifyStoreAsync(session, request, result);
            }

            return new StorefrontOrderCancelOutcome(result.Stage, Describe(request.OrderNumber, result));
        }
        finally
        {
            InProgress.TryRemove(key, out _);
        }
    }

    private async Task<StorefrontGatewayCancelResult?> CancelOnSiteAsync(
        StorefrontWidget widget, IStorefrontOrderCancelGateway gateway, StorefrontChatSession session, StorefrontOrderCancelRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var policy = await PolicyOfAsync(widget, gateway, [request.OrderNumber], cancellationToken);
            var result = await gateway.CancelOrderAsync(
                widget.CompanyId,
                new StorefrontGatewayCancelRequest(request.OrderNumber, policy.IsRequestOnly, policy.AllowedStatuses),
                cancellationToken);

            return result is { Stage: StorefrontOrderCancelStage.CancelRequested } && policy.RequestedOrders.Contains(request.OrderNumber)
                ? result with { IsChanged = false }
                : result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette sipariş iptal edilemedi. Session={SessionId}", session.Id);
            throw StorefrontErrors.OrderCancelFailed;
        }
    }

    private async Task<StorefrontOrderCancelPolicy> PolicyOfAsync(
        StorefrontWidget widget, IStorefrontOrderCancelGateway gateway, IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
        => new(
            widget.OrderCancelMode,
            StorefrontCancelStatusRules.Resolve(widget.OrderCancelStatusCodes, gateway.CancelStatuses),
            gateway.GetCancelStage,
            widget.OrderCancelMode == StorefrontCodes.OrderCancelModes.Request && !gateway.HasCancelRequestStatus
                ? await ReadRequestedOrdersAsync(widget.CompanyId, orderNumbers, cancellationToken)
                : new HashSet<string>());

    /// <summary>Sitede iptal talebi durumu yoksa talebin alındığı yalnız buradaki kayıttan bilinir.</summary>
    private async Task<IReadOnlySet<string>> ReadRequestedOrdersAsync(
        Guid companyId, IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
    {
        var numbers = orderNumbers.Select(n => n.Trim()).ToList();
        var requested = numbers.Count == 0
            ? []
            : await cancellationRepository
                .GetWhere(c => c.CompanyId == companyId && c.IsRequest && numbers.Contains(c.OrderNumber), tracking: false)
                .Select(c => c.OrderNumber)
                .ToListAsync(cancellationToken);
        return requested.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Sipariş iptal edildi; ziyaretçi sayfayı kapatsa da mağazaya haber gider.</summary>
    private Task NotifyStoreAsync(StorefrontChatSession session, StorefrontOrderCancelRequest request, StorefrontGatewayCancelResult result)
        => pushNotifier.NotifyOrderCancelledAsync(
            new StorefrontOrderCancelPush(
                session.CompanyId,
                session.Id,
                request.OrderNumber,
                request.CustomerName,
                request.VerifiedPhone,
                request.PaymentName,
                IsRequest: result.Stage == StorefrontOrderCancelStage.CancelRequested,
                result.IsPaid,
                result.IsExported),
            CancellationToken.None);

    private static string Describe(string orderNumber, StorefrontGatewayCancelResult result) => result switch
    {
        { Stage: StorefrontOrderCancelStage.Cancelled, IsChanged: true } =>
            $"{orderNumber} numaralı siparişiniz iptal edildi.{(result.IsPaid ? " Ödediğiniz tutarın iadesini mağaza yapacak." : null)}",
        { Stage: StorefrontOrderCancelStage.CancelRequested, IsChanged: true } =>
            $"{orderNumber} numaralı siparişiniz için iptal talebiniz mağazaya iletildi. Siparişiniz, mağaza talebinizi onaylayınca iptal edilir.",
        { Stage: StorefrontOrderCancelStage.Cancelled } => $"{orderNumber} numaralı siparişiniz zaten iptal edilmiş.",
        { Stage: StorefrontOrderCancelStage.CancelRequested } =>
            $"{orderNumber} numaralı siparişiniz için iptal talebi zaten alınmış; mağaza sonuçlandıracak.",
        _ => $"{orderNumber} numaralı siparişiniz bu aşamada sohbetten iptal edilemiyor. Yardım için mağazayla iletişime geçebilirsiniz.",
    };
}
