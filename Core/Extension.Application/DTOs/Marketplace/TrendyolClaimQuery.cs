using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol iade taleplerini (claim) listeleme parametreleri (getClaims).
/// ClaimIds verildiğinde Trendyol diğer tüm filtreleri yok sayar.
/// </summary>
/// <param name="ClaimIds">Virgülle ayrılmış iade paketi id listesi; verilirse diğer filtreler uygulanmaz.</param>
/// <param name="ClaimItemStatus">Created, WaitingInAction, Accepted, Cancelled, Rejected, Unresolved, InAnalysis veya WaitingFraudCheck.</param>
/// <param name="OrderNumber">Sipariş numarası filtresi.</param>
/// <param name="StartDate">İade paketi oluşturma tarihi başlangıcı.</param>
/// <param name="EndDate">İade paketi oluşturma tarihi bitişi.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu, en fazla 50.</param>
public sealed record TrendyolClaimQuery(
    string? ClaimIds = null,
    string? ClaimItemStatus = null,
    string? OrderNumber = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Trendyol iade kalemlerini onaylama isteği (approveClaimLineItems).
/// Yalnızca WaitingInAction durumundaki kalemler onaylanabilir; onaylanan kalemler WaitingFraudCheck üzerinden Accepted'a geçer.
/// </summary>
/// <param name="ClaimId">İade paketi id değeri (getClaims çıktısındaki id).</param>
/// <param name="ClaimLineItemIds">Onaylanacak iade kalemi id listesi (getClaims çıktısındaki items[].claimItems[].id).</param>
public sealed record TrendyolApproveClaimItemsRequest(
    string? ClaimId = null,
    IReadOnlyList<string>? ClaimLineItemIds = null);
