using System;
using Storefront.Application.DTOs.Order;
using Storefront.Domain.Constants;

namespace Storefront.Application.DTOs.Chat;

/// <summary>
/// Mağazanın sipariş iptali kuralı. Mode: StorefrontCodes.OrderCancelModes; CanCancelWhilePreparing: hazırlanan sipariş de
/// (kargoya verilene kadar) iptal edilebilir. GetStage: platformun durum kodundan siparişin aşaması.
/// </summary>
public sealed record StorefrontOrderCancelPolicy(
    string Mode,
    bool CanCancelWhilePreparing,
    Func<int, bool, StorefrontOrderCancelStage> GetStage)
{
    public bool IsRequestOnly => Mode == StorefrontCodes.OrderCancelModes.Request;

    public bool Allows(StorefrontOrderCancelStage stage) => stage == StorefrontOrderCancelStage.AwaitingPreparation
        || (stage == StorefrontOrderCancelStage.Preparing && CanCancelWhilePreparing);
}

/// <summary>İptal edilecek sipariş; ad, telefon ve ödeme yalnız mağazaya giden bildirimde kullanılır.</summary>
public sealed record StorefrontOrderCancelRequest(
    string OrderNumber,
    string VerifiedPhone,
    string? CustomerName,
    string? PaymentName);

/// <summary>İptalin sonucu: siparişin yeni aşaması ve ziyaretçiye yazılacak mesaj.</summary>
public sealed record StorefrontOrderCancelOutcome(StorefrontOrderCancelStage Stage, string Text);
