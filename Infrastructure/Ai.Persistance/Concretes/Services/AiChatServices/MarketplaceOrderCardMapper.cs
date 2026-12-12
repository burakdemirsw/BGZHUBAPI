using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ai.Application.DTOs.Ai;
using Extension.Application.DTOs.Marketplace;
using TicimaxOrderService;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Hepsiburada, Trendyol, Shopify, Ikas ve Ticimax servislerinin kendine özgü sipariş
/// modellerini <see cref="MarketplaceOrderCard"/> ortak modeline dönüştürür. Böylece hangi
/// pazaryerinden geldiğine bakılmaksızın UI tarafında tek bir kart bileşeniyle gösterilebilir.
/// </summary>
public static class MarketplaceOrderCardMapper
{
    // ══════════════════════════════════════════════════════════════
    // Hepsiburada
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Hepsiburada paket/sipariş listesi öğesini (GetOrdersAsync) ortak modele çevirir.
    /// Bu uç yalnızca sınırlı alanlar döndürür; sipariş, müşteri ve ürün detayı içermez.
    /// </summary>
    public static MarketplaceOrderCard ToOrderCard(this HepsiburadaOrderListItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var orderNumber = item.OrderNumber ?? item.OrderNumbers.FirstOrDefault() ?? string.Empty;

        return new MarketplaceOrderCard(
            Provider: "hepsiburada",
            OrderNumber: orderNumber,
            OrderId: item.Id,
            CargoTrackingNumber: item.PackageNumber);
    }

    /// <summary>
    /// Hepsiburada sipariş detayını (customer, invoice, items) ortak modele çevirir.
    /// </summary>
    public static MarketplaceOrderCard ToOrderCard(this HepsiburadaOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var firstItem = order.Items.FirstOrDefault();

        return new MarketplaceOrderCard(
            Provider: "hepsiburada",
            OrderNumber: order.OrderNumber ?? string.Empty,
            OrderId: order.OrderId,
            OrderDate: order.OrderDate ?? order.CreatedDate,
            Status: firstItem?.Status,
            PaymentStatus: order.PaymentStatus,
            TotalPrice: order.Items.Sum(i => i.TotalPrice?.Amount ?? 0m),
            Currency: firstItem?.TotalPrice?.Currency,
            CustomerName: order.Customer?.Name,
            CargoCompany: firstItem?.CargoCompany,
            CargoTrackingUrl: firstItem?.CargoCompanyModel?.TrackingUrl,
            ShippingAddress: order.DeliveryAddress?.ToOrderAddress(),
            BillingAddress: order.Invoice?.Address?.ToOrderAddress(),
            Items: order.Items.Select(i => i.ToOrderItem()).ToList(),
            Invoice: order.Invoice is null ? null : BuildInvoice(
                taxOffice: order.Invoice.TaxOffice,
                taxNumber: order.Invoice.TaxNumber,
                identityNumber: order.Invoice.TurkishIdentityNumber));
    }

    private static MarketplaceOrderAddress ToOrderAddress(this HepsiburadaAddress address) => new(
        FullName: address.Name,
        AddressLine: address.Address,
        District: address.District,
        City: address.City,
        PostalCode: address.PostalCode,
        CountryCode: address.CountryCode,
        Phone: address.PhoneNumber);

    private static MarketplaceOrderItem ToOrderItem(this HepsiburadaOrderItem item) => new(
        Name: item.Name,
        Sku: item.MerchantSku ?? item.Sku,
        Barcode: item.ProductBarcode ?? item.Barcode,
        Quantity: item.Quantity,
        UnitPrice: item.UnitPrice?.Amount,
        TotalPrice: item.TotalPrice?.Amount);

    // ══════════════════════════════════════════════════════════════
    // Trendyol
    // ══════════════════════════════════════════════════════════════

    public static MarketplaceOrderCard ToOrderCard(this TrendyolOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var customerName = string.Join(" ", new[] { order.CustomerFirstName, order.CustomerLastName }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

        return new MarketplaceOrderCard(
            Provider: "trendyol",
            OrderNumber: order.OrderNumber ?? string.Empty,
            OrderId: order.ShipmentPackageId?.ToString(CultureInfo.InvariantCulture),
            // Trendyol sipariş tarihini Türkiye saatinin milisaniye karşılığı olarak verir; UTC sayılırsa ekranda 3 saat ileri görünür.
            OrderDate: FromUnixMilliseconds(order.OrderDate) is { } orderDate ? DateTime.SpecifyKind(orderDate, DateTimeKind.Unspecified) : null,
            Status: order.ShipmentPackageStatus ?? order.Status,
            TotalPrice: order.PackageTotalPrice ?? order.PackageGrossAmount,
            Currency: order.CurrencyCode,
            CustomerName: string.IsNullOrWhiteSpace(customerName) ? null : customerName,
            CustomerEmail: order.CustomerEmail,
            CargoCompany: order.CargoProviderName,
            CargoTrackingNumber: order.CargoTrackingNumber,
            CargoTrackingUrl: order.CargoTrackingLink,
            ShippingAddress: order.ShipmentAddress?.ToOrderAddress(),
            BillingAddress: order.InvoiceAddress?.ToOrderAddress(),
            Items: order.Lines.Select(l => l.ToOrderItem()).ToList(),
            Invoice: BuildInvoice(
                invoiceNumber: order.InvoiceNumber,
                invoiceUrl: order.InvoiceLink,
                isCorporate: order.IsCommercial == true,
                companyName: order.InvoiceAddress?.Company,
                taxOffice: order.InvoiceAddress?.TaxOffice,
                taxNumber: order.InvoiceAddress?.TaxNumber ?? order.TaxNumber,
                identityNumber: order.IdentityNumber));
    }

    private static MarketplaceOrderAddress ToOrderAddress(this TrendyolAddress address) => new(
        FullName: address.FullName ?? string.Join(" ", new[] { address.FirstName, address.LastName }.Where(p => !string.IsNullOrWhiteSpace(p))),
        AddressLine: address.FullAddress ?? address.Address1,
        District: address.District,
        City: address.City,
        PostalCode: address.PostalCode,
        CountryCode: address.CountryCode,
        Phone: address.Phone);

    private static MarketplaceOrderItem ToOrderItem(this TrendyolOrderLine line) => new(
        Name: line.ProductName,
        Sku: line.StockCode,
        Barcode: line.Barcode,
        Quantity: line.Quantity ?? 0,
        UnitPrice: line.LineUnitPrice,
        TotalPrice: line.LineUnitPrice * line.Quantity);

    private static DateTime? FromUnixMilliseconds(long? milliseconds)
        => milliseconds is null or 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(milliseconds.Value).UtcDateTime;

    // ══════════════════════════════════════════════════════════════
    // Shopify
    // ══════════════════════════════════════════════════════════════

    public static MarketplaceOrderCard ToOrderCard(this ShopifyOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var fulfillmentTracking = order.Fulfillments?
            .SelectMany(f => f.TrackingInfo ?? [])
            .FirstOrDefault();

        var lineItems = order.LineItems?.Edges?
            .Select(e => e.Node)
            .Where(node => node is not null)
            .Select(node => node!.ToOrderItem())
            .ToList() ?? [];

        return new MarketplaceOrderCard(
            Provider: "shopify",
            OrderNumber: order.Name ?? order.Number?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            OrderId: order.Id,
            OrderDate: ParseDate(order.CreatedAt ?? order.ProcessedAt),
            Status: order.DisplayFulfillmentStatus,
            PaymentStatus: order.DisplayFinancialStatus,
            TotalPrice: ParseDecimal(order.TotalPriceSet?.ShopMoney?.Amount),
            Currency: order.CurrencyCode ?? order.TotalPriceSet?.ShopMoney?.CurrencyCode,
            CustomerName: order.Customer?.DisplayName
                ?? string.Join(" ", new[] { order.Customer?.FirstName, order.Customer?.LastName }.Where(p => !string.IsNullOrWhiteSpace(p))),
            CustomerEmail: order.Email ?? order.Customer?.DefaultEmailAddress?.EmailAddress ?? order.Customer?.Email,
            CustomerPhone: order.Phone ?? order.Customer?.Phone,
            CargoCompany: fulfillmentTracking?.Company,
            CargoTrackingNumber: fulfillmentTracking?.Number,
            CargoTrackingUrl: fulfillmentTracking?.Url,
            ShippingAddress: order.ShippingAddress?.ToOrderAddress(),
            BillingAddress: order.BillingAddress?.ToOrderAddress(),
            Items: lineItems,
            Note: order.Note);
    }

    private static MarketplaceOrderAddress ToOrderAddress(this ShopifyAddress address) => new(
        FullName: address.Name ?? string.Join(" ", new[] { address.FirstName, address.LastName }.Where(p => !string.IsNullOrWhiteSpace(p))),
        AddressLine: string.Join(" ", new[] { address.Address1, address.Address2 }.Where(p => !string.IsNullOrWhiteSpace(p))),
        District: address.Province,
        City: address.City,
        PostalCode: address.Zip,
        CountryCode: address.CountryCodeV2,
        Phone: address.Phone);

    private static MarketplaceOrderItem ToOrderItem(this ShopifyLineItem item)
    {
        var unitPrice = ParseDecimal(item.DiscountedUnitPriceSet?.ShopMoney?.Amount ?? item.OriginalUnitPriceSet?.ShopMoney?.Amount);
        var quantity = item.Quantity ?? 0;

        return new MarketplaceOrderItem(
            Name: item.Title ?? item.Name,
            Sku: item.Sku ?? item.Variant?.Sku,
            Barcode: item.Variant?.Barcode,
            Quantity: quantity,
            UnitPrice: unitPrice,
            TotalPrice: unitPrice.HasValue ? unitPrice.Value * quantity : null);
    }

    private static decimal? ParseDecimal(string? value)
        => decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : null;

    private static DateTime? ParseDate(string? value)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var result) ? result : null;

    // ══════════════════════════════════════════════════════════════
    // Ikas
    // ══════════════════════════════════════════════════════════════

    public static MarketplaceOrderCard ToOrderCard(this IkasOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var trackingInfo = order.OrderPackages.FirstOrDefault()?.TrackingInfo;
        var customerName = order.Customer?.FullName
            ?? string.Join(" ", new[] { order.Customer?.FirstName, order.Customer?.LastName }.Where(p => !string.IsNullOrWhiteSpace(p)));

        return new MarketplaceOrderCard(
            Provider: "ikas",
            OrderNumber: order.OrderNumber,
            OrderId: order.Id,
            OrderDate: FromUnixMilliseconds(order.OrderedAt != 0 ? order.OrderedAt : order.CreatedAt),
            Status: order.OrderPackageStatus,
            PaymentStatus: order.OrderPaymentStatus?.ToString(),
            TotalPrice: order.TotalFinalPrice ?? order.TotalPrice,
            Currency: order.CurrencyCode,
            CustomerName: string.IsNullOrWhiteSpace(customerName) ? null : customerName,
            CustomerEmail: order.Customer?.Email,
            CustomerPhone: order.Customer?.Phone,
            CargoCompany: trackingInfo?.CargoCompany,
            CargoTrackingNumber: trackingInfo?.TrackingNumber,
            CargoTrackingUrl: trackingInfo?.TrackingLink,
            ShippingAddress: order.ShippingAddress?.ToOrderAddress(),
            BillingAddress: order.BillingAddress?.ToOrderAddress(),
            Items: order.OrderLineItems.Select(l => l.ToOrderItem()).ToList(),
            Invoice: BuildInvoice(
                invoiceNumber: order.Invoices.FirstOrDefault()?.InvoiceNumber,
                companyName: order.BillingAddress?.Company,
                taxOffice: order.BillingAddress?.TaxOffice,
                taxNumber: order.BillingAddress?.TaxNumber,
                identityNumber: order.BillingAddress?.IdentityNumber),
            Note: order.Note);
    }

    private static MarketplaceOrderAddress ToOrderAddress(this IkasOrderAddress address) => new(
        FullName: string.Join(" ", new[] { address.FirstName, address.LastName }.Where(p => !string.IsNullOrWhiteSpace(p))),
        AddressLine: string.Join(" ", new[] { address.AddressLine1, address.AddressLine2 }.Where(p => !string.IsNullOrWhiteSpace(p))),
        District: address.District?.Name,
        City: address.City?.Name,
        PostalCode: address.PostalCode,
        CountryCode: address.Country?.Iso2,
        Phone: address.Phone);

    private static MarketplaceOrderItem ToOrderItem(this IkasOrderLineItem item) => new(
        Name: item.Variant?.Name,
        Sku: item.Variant?.Sku,
        Barcode: item.Variant?.BarcodeList.FirstOrDefault(),
        Quantity: item.Quantity,
        UnitPrice: item.Price,
        TotalPrice: item.FinalPrice);

    // ══════════════════════════════════════════════════════════════
    // Ticimax
    // ══════════════════════════════════════════════════════════════

    public static MarketplaceOrderCard ToOrderCard(this WebSiparis order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new MarketplaceOrderCard(
            Provider: "ticimax",
            OrderNumber: order.SiparisNo ?? string.Empty,
            OrderId: order.ID.ToString(CultureInfo.InvariantCulture),
            OrderDate: order.SiparisTarihi,
            Status: order.SiparisDurumu,
            TotalPrice: (decimal)order.ToplamTutar,
            Currency: order.ParaBirimi,
            CustomerName: order.AdiSoyadi,
            CustomerPhone: order.TeslimatAdresi?.AliciTelefon,
            CargoCompany: order.KargoFirmaTanim,
            CargoTrackingNumber: order.KargoTakipNo,
            CargoTrackingUrl: order.KargoTakipLink,
            ShippingAddress: order.TeslimatAdresi?.ToOrderAddress(),
            BillingAddress: order.FaturaAdresi?.ToOrderAddress(order.AdiSoyadi),
            Items: order.Urunler.Select(u => u.ToOrderItem()).ToList(),
            Invoice: BuildInvoice(
                invoiceNumber: order.FaturaNo,
                // Ticimax faturası kesilmemiş siparişte tarih alanını DateTime.MinValue döndürür.
                invoiceDate: order.FaturaTarihi == DateTime.MinValue ? null : order.FaturaTarihi,
                invoiceUrl: string.IsNullOrWhiteSpace(order.FaturaUrl) ? order.EFaturaUrl : order.FaturaUrl,
                companyName: order.FaturaAdresi?.FirmaAdi,
                taxOffice: order.FaturaAdresi?.VergiDairesi,
                taxNumber: order.FaturaAdresi?.VergiNo),
            Note: order.SiparisNotu);
    }

    private static MarketplaceOrderAddress ToOrderAddress(this TeslimatAdres address) => new(
        FullName: address.AliciAdi,
        AddressLine: address.Adres,
        District: address.Ilce,
        City: address.Il,
        PostalCode: address.PostaKodu,
        CountryCode: address.Ulke?.Alpha2Code,
        Phone: address.AliciTelefon);

    private static MarketplaceOrderAddress ToOrderAddress(this FaturaAdres address, string? fallbackName) => new(
        FullName: string.IsNullOrWhiteSpace(fallbackName) ? address.FirmaAdi : fallbackName,
        AddressLine: address.Adres,
        District: address.Ilce,
        City: address.Il,
        PostalCode: null,
        CountryCode: address.Ulke?.Alpha2Code,
        Phone: address.AliciTelefon);

    private static MarketplaceOrderItem ToOrderItem(this WebSiparisUrun item) => new(
        Name: item.UrunAdi,
        Sku: item.StokKodu,
        Barcode: item.Barkod,
        Quantity: (int)item.Adet,
        UnitPrice: (decimal)item.SatisAniSatisFiyat,
        TotalPrice: (decimal)(item.SatisAniSatisFiyat * item.Adet),
        ImageUrl: item.ResimYolu);

    // ══════════════════════════════════════════════════════════════
    // Ortak
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sağlayıcıdan gelen fatura alanlarını ortak modele toplar. Hiçbir alan dolu değilse
    /// UI'da boş fatura bölümü çizilmemesi için null döner.
    /// </summary>
    private static MarketplaceOrderInvoice? BuildInvoice(
        string? invoiceNumber = null,
        DateTime? invoiceDate = null,
        string? invoiceUrl = null,
        bool isCorporate = false,
        string? companyName = null,
        string? taxOffice = null,
        string? taxNumber = null,
        string? identityNumber = null)
    {
        var invoice = new MarketplaceOrderInvoice(
            InvoiceNumber: NullIfEmpty(invoiceNumber),
            InvoiceDate: invoiceDate,
            InvoiceUrl: NullIfEmpty(invoiceUrl),
            // Sağlayıcı kurumsal bayrağı göndermese de vergi no/firma adı varsa fatura kurumsaldır.
            IsCorporate: isCorporate || !string.IsNullOrWhiteSpace(taxNumber) || !string.IsNullOrWhiteSpace(companyName),
            CompanyName: NullIfEmpty(companyName),
            TaxOffice: NullIfEmpty(taxOffice),
            TaxNumber: NullIfEmpty(taxNumber),
            IdentityNumber: NullIfEmpty(identityNumber));

        return invoice == new MarketplaceOrderInvoice() ? null : invoice;
    }

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
