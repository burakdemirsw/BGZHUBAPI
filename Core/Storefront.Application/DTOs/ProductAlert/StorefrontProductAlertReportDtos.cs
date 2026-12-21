using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.ProductAlert;

/// <summary>
/// Panel: Haber Bekleyenler → Rapor. Tarihler Türkiye günüdür (ikisi de dahil); verilmezse bugünle birlikte son 30 gün, en çok 366
/// gün. Şirket istekte gelmez.
/// </summary>
public record StorefrontProductAlertReportRequest(DateTime? StartDate = null, DateTime? EndDate = null);

/// <summary>
/// Dönemin özeti. Requests dönemde bırakılan haber istekleri, People onlardaki farklı telefon / e-posta. Sent dönemde giden haber
/// (SMS ya da e-posta; gittiği güne göre); AverageWaitSeconds bu haberlerin istekten habere geçen ortalama süresi (yoksa null).
/// Orders / Revenue haberi giden müşterinin, haberden sonraki <see cref="StorefrontProductAlertReportResponse.OrderWindowDays"/> günde
/// verdiği siparişler (sipariş günü dönemde): sohbette verilen ya da sitede verilip sohbetle eşleşen sipariş; ön sipariş, iptal ve
/// iade sayılmaz, bir sipariş bir kez sayılır. WaitingNow / WaitingProducts dönemden bağımsızdır: bugün haber bekleyen istek ve ürün.
/// </summary>
public record StorefrontProductAlertReportTotals(
    int Requests,
    int People,
    int Sent,
    long? AverageWaitSeconds,
    int Orders,
    decimal Revenue,
    int WaitingNow,
    int WaitingProducts);

/// <summary>Haber türünün (Type: <see cref="StorefrontProductAlertTypes"/>) aynı sayıları; sipariş, ondan önceki son haberin türüne yazılır.</summary>
public record StorefrontProductAlertReportType(string Type, int Requests, int Sent, int Orders, decimal Revenue, int WaitingNow);

/// <summary>Dönemde bırakılan isteklerin bugünkü durumu; Waiting SMS'i o an gönderilenleri de kapsar.</summary>
public record StorefrontProductAlertReportStatuses(int Waiting, int Sent, int Failed, int Expired);

/// <summary>Dönemin bir Türkiye günü: o gün bırakılan istek ve giden haber SMS'i.</summary>
public record StorefrontProductAlertReportDay(DateTime Date, int Requests, int Sent);

/// <summary>
/// Dönemde en çok haber istenen ürün (tür başına ayrı satır): Requests istek, People farklı telefon; Sent ve Waiting bu isteklerden
/// haber verilen ve bugün hâlâ bekleyen.
/// </summary>
public record StorefrontProductAlertReportProduct(
    string Type,
    string ProductName,
    string? ProductUrl,
    string? ImageUrl,
    int Requests,
    int People,
    int Sent,
    int Waiting);

public record StorefrontProductAlertReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    int OrderWindowDays,
    StorefrontProductAlertReportTotals Totals,
    IReadOnlyList<StorefrontProductAlertReportType> Types,
    StorefrontProductAlertReportStatuses Statuses,
    IReadOnlyList<StorefrontProductAlertReportDay> Days,
    IReadOnlyList<StorefrontProductAlertReportProduct> TopProducts);
