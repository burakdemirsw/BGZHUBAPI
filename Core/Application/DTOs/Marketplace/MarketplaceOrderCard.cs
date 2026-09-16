using System;
using System.Collections.Generic;

namespace Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada, Trendyol, Shopify, Ikas ve Ticimax gibi farklı pazaryeri/website
/// entegrasyonlarından dönen siparişlerin UI'da tek tip bir kart olarak gösterilebilmesi
/// için ortak (normalize edilmiş) sipariş modeli.
/// </summary>
public sealed record MarketplaceOrderCard(
    string Provider,
    string OrderNumber,
    string? OrderId = null,
    DateTime? OrderDate = null,
    string? Status = null,
    string? PaymentStatus = null,
    decimal? TotalPrice = null,
    string? Currency = null,
    string? CustomerName = null,
    string? CustomerEmail = null,
    string? CustomerPhone = null,
    string? CargoCompany = null,
    string? CargoTrackingNumber = null,
    string? CargoTrackingUrl = null,
    MarketplaceOrderAddress? ShippingAddress = null,
    MarketplaceOrderAddress? BillingAddress = null,
    List<MarketplaceOrderItem>? Items = null,
    MarketplaceOrderInvoice? Invoice = null,
    string? Note = null);

/// <summary>
/// Ortak sipariş kartındaki fatura bilgisi. Fatura adresi <see cref="MarketplaceOrderCard.BillingAddress"/> içindedir.
/// </summary>
public sealed record MarketplaceOrderInvoice(
    string? InvoiceNumber = null,
    DateTime? InvoiceDate = null,
    string? InvoiceUrl = null,
    bool IsCorporate = false,
    string? CompanyName = null,
    string? TaxOffice = null,
    string? TaxNumber = null,
    string? IdentityNumber = null);

/// <summary>
/// Ortak sipariş kartındaki teslimat/fatura adresi.
/// </summary>
public sealed record MarketplaceOrderAddress(
    string? FullName = null,
    string? AddressLine = null,
    string? District = null,
    string? City = null,
    string? PostalCode = null,
    string? CountryCode = null,
    string? Phone = null);

/// <summary>
/// Ortak sipariş kartındaki ürün satırı.
/// </summary>
public sealed record MarketplaceOrderItem(
    string? Name = null,
    string? Sku = null,
    string? Barcode = null,
    int Quantity = 0,
    decimal? UnitPrice = null,
    decimal? TotalPrice = null,
    string? ImageUrl = null);
