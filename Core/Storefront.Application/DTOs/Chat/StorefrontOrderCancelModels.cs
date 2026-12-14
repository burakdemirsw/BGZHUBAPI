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
