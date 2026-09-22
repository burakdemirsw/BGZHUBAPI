using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix ürün (müşteri) sorusu listeleme parametreleri (GET pim/vendor/{vendorId}/question/filter).
/// </summary>
/// <param name="Barcode">Soruların ait olduğu ürün barkodu.</param>
/// <param name="StartDate">Bu tarihten sonraki sorular.</param>
/// <param name="EndDate">Bu tarihe kadar olan sorular.</param>
/// <param name="Sort">newest (varsayılan) veya oldest.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Limit">Sayfa boyutu (en fazla 50).</param>
public sealed record IdefixQuestionQuery(
    string? Barcode = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? Sort = null,
    int Page = 1,
    int Limit = 50);
