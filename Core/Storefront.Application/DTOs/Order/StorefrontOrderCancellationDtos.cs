using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Order;

/// <summary>Sohbetten yapılan iptalin ekrandaki durumu.</summary>
public static class StorefrontOrderCancellationStatuses
{
    /// <summary>Sipariş sitede iptal edildi.</summary>
    public const string Cancelled = "cancelled";
    /// <summary>Müşteri iptal istedi; mağaza sonuçlandırır.</summary>
    public const string Requested = "requested";

    public static string Of(bool isRequest) => isRequest ? Requested : Cancelled;
}

/// <summary>
/// Panel: müşterilerin sohbetten iptal ettiği siparişler. Şirket istekte gelmez. Search: sipariş no, müşteri adı, telefon, ürün.
/// Status: <see cref="StorefrontOrderCancellationStatuses"/>, boş hepsi. IsPaidOnly: yalnız tutarı mağazaya ödenmiş olanlar.
/// Tarihler iptal tarihine göre Türkiye günüdür (bitiş dahil).
/// </summary>
public record StorefrontOrderCancellationListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    bool IsPaidOnly = false,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// İptal edilen sipariş, iptal anındaki bilgileriyle. SessionId iptalin yapıldığı sohbettir; sipariş sohbetten verilmemiş
/// olabilir. IsPaid: para iadesini mağaza yapar. IsExported: sipariş başka bir programa da aktarılmıştı.
/// </summary>
public record StorefrontOrderCancellationListItemResponse(
    Guid Id,
    Guid SessionId,
    string Status,
    string OrderNumber,
    string? CustomerName,
    string? CustomerPhone,
    string? ProductSummary,
    int ItemCount,
    decimal OrderTotal,
    string? PaymentMethodName,
    bool IsPaid,
    bool IsExported,
    DateOnly? OrderDate,
    DateTime CreatedDate);

/// <summary>Arama ve tarihe uyan iptallerin dağılımı (seçili durumdan bağımsız); Paid iki durumu da kapsar.</summary>
public record StorefrontOrderCancellationCountsResponse(int All, int Cancelled, int Requested, int Paid);

/// <summary>TotalAmount: süzülen iptallerin (bütün sayfalar) sipariş tutarı.</summary>
public record StorefrontOrderCancellationListResponse(
    IReadOnlyList<StorefrontOrderCancellationListItemResponse> Items,
    int TotalCount,
    decimal TotalAmount,
    StorefrontOrderCancellationCountsResponse Counts);
