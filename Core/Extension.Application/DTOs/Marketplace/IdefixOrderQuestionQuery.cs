using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix sipariş sorusu listeleme parametreleri (GET pim/vendor/{vendorId}/order-question/filter).
/// </summary>
/// <param name="OrderNumber">İdefix ana sipariş numarası.</param>
/// <param name="ShipmentId">Sevkiyat numarası.</param>
/// <param name="Status">answered veya unanswered.</param>
/// <param name="StartDate">Bu tarihten sonraki sorular.</param>
/// <param name="EndDate">Bu tarihe kadar olan sorular.</param>
/// <param name="Sort">newest (varsayılan) veya oldest.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Limit">Sayfa boyutu.</param>
public sealed record IdefixOrderQuestionQuery(
    string? OrderNumber = null,
    long? ShipmentId = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? Sort = null,
    int Page = 1,
    int Limit = 50);
