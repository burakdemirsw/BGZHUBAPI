using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Constants;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Mağazanın sipariş iptali kuralı. Mode: StorefrontCodes.OrderCancelModes; AllowedStatuses: mağazanın iptaline izin verdiği sipariş
/// durumları (<see cref="StorefrontCancelStatus.Code"/>). GetPlatformStage: platformun durumundan siparişin aşaması.
/// RequestedOrders: iptal talebi sitede görünmeyen platformda, talebi daha önce alınmış siparişlerin numaraları.
/// </summary>
public sealed record StorefrontOrderCancelPolicy(
    string Mode,
    IReadOnlySet<string> AllowedStatuses,
    Func<string, bool, StorefrontOrderCancelStage> GetPlatformStage,
    IReadOnlySet<string> RequestedOrders)
{
    public bool IsRequestOnly => Mode == StorefrontCodes.OrderCancelModes.Request;

    /// <summary>Siparişin aşaması; kargoya verilmemiş olsa da mağazanın seçmediği durumdaki sipariş iptal edilemez.</summary>
    public StorefrontOrderCancelStage StageOf(string orderNumber, string statusKey, bool hasTrackingNumber)
        => GetPlatformStage(statusKey, hasTrackingNumber) switch
        {
            StorefrontOrderCancelStage.Cancellable when RequestedOrders.Contains(orderNumber) => StorefrontOrderCancelStage.CancelRequested,
            StorefrontOrderCancelStage.Cancellable when !AllowedStatuses.Contains(statusKey) => StorefrontOrderCancelStage.NotCancellable,
            var stage => stage,
        };
}

/// <summary>
/// İptal edilecek sipariş; numarası dışındaki bilgiler yalnız mağazaya giden bildirimde ve Siparişler → İptaller listesinde
/// kullanılır. ProductSummary: siparişteki ürünler, örn. "Keten Elbise (M / Siyah) x1, Kemer x2".
/// </summary>
public sealed record StorefrontOrderCancelRequest(
    string OrderNumber,
    string VerifiedPhone,
    string? CustomerName,
    string? PaymentName,
    DateOnly? OrderDate,
    decimal OrderTotal,
    int ItemCount,
    string? ProductSummary);

/// <summary>İptalin sonucu: siparişin yeni aşaması ve ziyaretçiye yazılacak mesaj.</summary>
public sealed record StorefrontOrderCancelOutcome(StorefrontOrderCancelStage Stage, string Text);
