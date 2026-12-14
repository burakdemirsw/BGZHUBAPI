using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <inheritdoc />
public class StorefrontOrderCancelService(
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontOrderCancellationRecorder recorder,
    IStorefrontPushNotifier pushNotifier,
    ILogger<StorefrontOrderCancelService> logger) : IStorefrontOrderCancelService
{
    /// <summary>İptali süren siparişler: iki sekmeden aynı anda basılınca siteye iki kez yazılıp stok iki kez geri alınmasın.</summary>
    private static readonly ConcurrentDictionary<(Guid CompanyId, string OrderNumber), byte> InProgress = new();

    /// <inheritdoc />
    public async Task<StorefrontOrderCancelPolicy?> GetPolicyAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
        => widget is { IsOrderStatusEnabled: true, IsOrderCancelEnabled: true }
            && await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is IStorefrontOrderCancelGateway gateway
                ? PolicyOf(widget, gateway)
                : null;

    /// <inheritdoc />
    public async Task<StorefrontOrderCancelOutcome> CancelAsync(
        StorefrontWidget widget, StorefrontChatSession session, StorefrontOrderCancelRequest request, CancellationToken cancellationToken = default)
    {
        if (!widget.IsOrderCancelEnabled || await gatewayResolver.FindAsync(widget.CompanyExtensionId, cancellationToken) is not IStorefrontOrderCancelGateway gateway)
            throw StorefrontErrors.OrderCancelUnavailable;

        var policy = PolicyOf(widget, gateway);
        var key = (widget.CompanyId, request.OrderNumber);
        if (!InProgress.TryAdd(key, 0))
            throw StorefrontErrors.OrderCancelInProgress;

        StorefrontGatewayCancelResult? result;
        try
        {
            result = await gateway.CancelOrderAsync(
                widget.CompanyId,
                new StorefrontGatewayCancelRequest(request.OrderNumber, policy.IsRequestOnly, policy.CanCancelWhilePreparing),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbette sipariş iptal edilemedi. Session={SessionId}", session.Id);
            throw StorefrontErrors.OrderCancelFailed;
        }
        finally
        {
            InProgress.TryRemove(key, out _);
        }

        if (result is null)
            throw StorefrontErrors.OrderCancelUnavailable;
        if (result.IsChanged)
        {
            await recorder.RecordAsync(session, request, result);
            await NotifyStoreAsync(session, request, result);
        }

        return new StorefrontOrderCancelOutcome(result.Stage, Describe(request.OrderNumber, result));
    }

    private static StorefrontOrderCancelPolicy PolicyOf(StorefrontWidget widget, IStorefrontOrderCancelGateway gateway) => new(
        widget.OrderCancelMode,
        widget.OrderCancelLimit == StorefrontCodes.OrderCancelLimits.BeforeShipping,
        gateway.GetCancelStage);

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
