using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş select sorgu parametreleri.
/// </summary>
/// <param name="DateType">
/// Sohbet aracında tarihlerin neye uygulanacağı: <see cref="StatusDateType"/> ise paketin <paramref name="Status"/>
/// durumuna geçtiği an, <see cref="LastMovementDateType"/> ise son hareketi, boş ya da başka değerde sipariş tarihi.
/// </param>
public sealed record TrendyolOrderQuery(
    string? OrderNumber = null,
    string? PackageNumber = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 50,
    string? DateType = null)
{
    public const string OrderDateType = "orderDate";
    public const string StatusDateType = "statusDate";
    public const string LastMovementDateType = "lastMovement";

    public bool IsByStatusDate => StatusDateType.Equals(DateType?.Trim(), StringComparison.OrdinalIgnoreCase);

    public bool IsByLastMovement => LastMovementDateType.Equals(DateType?.Trim(), StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Trendyol tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record TrendyolOrderNumberQuery(string? OrderNumber = null);

/// <summary>
/// Trendyol tekil paket sorgusu (paket numarası bazlı).
/// </summary>
public sealed record TrendyolPackageNumberQuery(string? PackageNumber = null);

/// <summary>
/// Trendyol paketine fatura linki gönderme isteği (sendInvoiceLink). Trendyol linki kontrol edip müşteriye iletir; paket başına
/// tek fatura kabul eder.
/// </summary>
/// <param name="ShipmentPackageId">Faturanın ait olduğu paket (sipariş sorgusundaki shipmentPackageId).</param>
/// <param name="InvoiceLink">Fatura PDF'inin http / https adresi; Trendyol'un kuralı gereği 10 yıl açık kalmalıdır.</param>
/// <param name="InvoiceNumber">Fatura numarası; mikro ihracat paketinde zorunlu.</param>
/// <param name="InvoiceDate">Fatura tarihi (saat dilimi yoksa Türkiye saati); mikro ihracat paketinde zorunlu.</param>
public sealed record TrendyolSendInvoiceLinkRequest(
    long? ShipmentPackageId = null,
    string? InvoiceLink = null,
    string? InvoiceNumber = null,
    DateTime? InvoiceDate = null);
