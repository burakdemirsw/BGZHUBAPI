using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix iade listeleme parametreleri (GET oms/{vendorId}/claim-list).
/// </summary>
/// <param name="Ids">İade (claim) numaraları; birden fazlası virgülle ayrılır.</param>
/// <param name="OrderNumber">İdefix ana sipariş numarası.</param>
/// <param name="ClaimReason">İade sebep id'si.</param>
/// <param name="StartDate">Bu tarihten sonraki iadeler.</param>
/// <param name="EndDate">Bu tarihe kadar olan iadeler.</param>
/// <param name="LastUpdatedAt">Durumu bu tarihten sonra güncellenen iadeler.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Limit">Sayfa boyutu.</param>
public sealed record IdefixClaimQuery(
    string? Ids = null,
    string? OrderNumber = null,
    long? ClaimReason = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    DateTime? LastUpdatedAt = null,
    int Page = 1,
    int Limit = 50);
