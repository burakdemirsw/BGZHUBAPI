using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Context.Configurations;
using Wms.Application.DTOs.OrderImport;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>Siteden okunan sipariş: kaydedilecek özeti ve yalnız otomasyonların baktığı bilgiler (tutar, müşteri iletişimi).</summary>
/// <param name="IsCancellation">Sipariş iptal edildi; tamamlanmamış sepet ve silinen sipariş iptal sayılmaz.</param>
/// <param name="Phones">Müşterinin, teslimat ve fatura alıcısının telefonu; kaydedilmez.</param>
/// <param name="Emails">Müşterinin e-postası; kaydedilmez.</param>
internal sealed record SmartAlertReadOrder(
    SmartAlertOrder Order,
    bool IsCancellation,
    decimal Total,
    string? CurrencyCode,
    IReadOnlyList<string?> Phones,
    IReadOnlyList<string?> Emails);

/// <summary>Sitenin siparişini uygulamanın özetine çevirir. Müşteri adı, telefonu ve adresi kaydedilmez.</summary>
internal static class SmartAlertOrderMapper
{
    public static SmartAlertReadOrder Map(SmartAlertChannel channel, WmsOrderImportRequest order, DateTime now)
    {
        var traits = SmartAlertChannels.Get(channel.ProviderCode);
        var orderDate = traits.OrderDateToUtc(order.OrderDate);
        var status = SmartAlertOrderStatusMap.Map(traits, order.SourceStatus);
        var summary = new SmartAlertOrder
        {
            Id = Guid.NewGuid(),
            CompanyId = channel.CompanyId,
            CompanyExtensionId = channel.CompanyExtensionId,
            SourceOrderKey = SmartAlertText.Clean(order.SourceOrderKey, SmartAlertColumnLengths.OrderKey) ?? string.Empty,
            OrderNumber = SmartAlertText.Clean(order.DocumentNumber, SmartAlertColumnLengths.OrderKey) ?? string.Empty,
            // Sitenin saati ileriyse sipariş gelecekte görünmesin.
            OrderDate = orderDate > now ? now : orderDate,
            StatusCode = status.Code,
            // İptal anını kayıt yazılırken depo belirler: iptal sürüyorsa ilk fark edilen an korunur.
            CancelledDate = status.IsCancellation ? now : null,
            CreatedDate = now,
            UpdatedDate = now,
            Lines = order.Lines.Where(l => !l.IsServiceLine).Select(l => MapLine(channel.CompanyId, l, now)).ToList()
        };

        return new SmartAlertReadOrder(
            summary,
            status.IsCancellation,
            TotalOf(order),
            order.CurrencyCode,
            [order.Customer?.Phone, order.ShippingAddress?.Phone, order.BillingAddress?.Phone],
            [order.Customer?.Email]);
    }

    /// <summary>Sipariş tutarı: iptal edilmeyen adetlerin indirimli fiyatı (sipariş indirimi payı düşülür) + kargo.</summary>
    private static decimal TotalOf(WmsOrderImportRequest order)
    {
        var lines = order.Lines.Sum(l =>
        {
            if (l.Quantity <= 0)
                return 0m;

            var quantity = Math.Clamp(l.Quantity - l.CancelledQuantity, 0, l.Quantity);
            var discountShare = l.OrderDiscountShare * quantity / l.Quantity;
            return (l.UnitPriceGross - l.UnitDiscount) * quantity - discountShare;
        });
        return Math.Max(0, Math.Round(lines + order.ShippingFee, 2));
    }

    private static SmartAlertOrderLine MapLine(Guid companyId, WmsImportLine line, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId,
        ExternalProductId = SmartAlertText.Clean(line.ExternalProductId, SmartAlertColumnLengths.ExternalId),
        Barcode = SmartAlertText.Clean(line.Barcode, SmartAlertColumnLengths.ProductCode),
        StockCode = SmartAlertText.Clean(line.StockCode, SmartAlertColumnLengths.ProductCode),
        ProductName = SmartAlertText.Clean(line.ProductName, SmartAlertColumnLengths.ProductName),
        Quantity = line.Quantity,
        CancelledQuantity = Math.Clamp(line.CancelledQuantity, 0, Math.Max(line.Quantity, 0)),
        CreatedDate = now,
        UpdatedDate = now
    };
}
