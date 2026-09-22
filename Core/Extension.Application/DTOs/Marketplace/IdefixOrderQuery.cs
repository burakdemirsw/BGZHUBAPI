using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix sevkiyat (shipment) listeleme parametreleri (GET oms/{vendorId}/list).
/// İdefix'te satıcı bazındaki sipariş "shipment"tır; <c>OrderNumber</c> ana sipariş numarası, <c>Ids</c> sevkiyat numarasıdır.
/// </summary>
/// <param name="Ids">Sevkiyat numaraları; birden fazlası virgülle ayrılır.</param>
/// <param name="OrderNumber">İdefix ana sipariş numarası (ör. IDE642eabe9bd3b2).</param>
/// <param name="State">Sevkiyat durumu (created, shipment_ready, shipment_picking, shipment_invoiced, shipment_in_cargo ...).</param>
/// <param name="StartDate">Bu tarihten sonraki sevkiyatlar.</param>
/// <param name="EndDate">Bu tarihe kadar olan sevkiyatlar.</param>
/// <param name="LastUpdatedAt">Durumu bu tarihten sonra güncellenen sevkiyatlar.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Limit">Sayfa boyutu.</param>
/// <param name="SortByField">id, createAt veya updateAt.</param>
/// <param name="SortDirection">desc veya asc.</param>
public sealed record IdefixOrderQuery(
    string? Ids = null,
    string? OrderNumber = null,
    string? State = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    DateTime? LastUpdatedAt = null,
    int Page = 1,
    int Limit = 50,
    string? SortByField = null,
    string? SortDirection = null);
