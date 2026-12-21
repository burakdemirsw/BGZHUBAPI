using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify'da sohbetten açılan, ödemesi beklenen sipariş (havale / EFT, kapıda ödeme). Tutarlar KDV dahildir, siparişin para
/// biriminde. CustomerId: Shopify müşterisinin numarası (sayı ya da gid); boşsa müşteri <see cref="Customer"/> bilgileriyle açılır.
/// PaymentName: siparişte ödeme yöntemi olarak görünen ad. Tags: siparişe yazılan etiketler (sipariş kaynağı).
/// </summary>
public sealed record ShopifyOrderCreateRequest(
    string CurrencyCode,
    string? CustomerId,
    ShopifyOrderCreateCustomer Customer,
    ShopifyOrderCreateAddress Address,
    IReadOnlyList<ShopifyOrderCreateLine> Lines,
    IReadOnlyList<ShopifyOrderCreateCharge> ShippingLines,
    ShopifyOrderCreateCharge? Discount,
    string PaymentName,
    decimal GrandTotal,
    string? Note,
    IReadOnlyList<string> Tags);

/// <summary>Siparişin müşterisi. Phone: uluslararası biçimde (+905XXXXXXXXX).</summary>
public sealed record ShopifyOrderCreateCustomer(string FirstName, string LastName, string Phone, string? Email);

/// <summary>
/// Teslimat (ve fatura) adresi. Türkiye'de Shopify ili il koduyla (<see cref="ProvinceCode"/>, "TR-34"), ilçeyi <see cref="City"/>
/// alanında tutar; il kodu bilinmiyorsa City ilçe ve ili birlikte taşır. CountryCode: iki harfli ülke kodu (TR).
/// </summary>
public sealed record ShopifyOrderCreateAddress(
    string FirstName,
    string LastName,
    string Phone,
    string AddressLine,
    string City,
    string? ProvinceCode,
    string CountryCode,
    string? PostalCode);

/// <summary>Sipariş satırı: varyantın numarası (sayı ya da gid), adet ve KDV dahil birim fiyat.</summary>
public sealed record ShopifyOrderCreateLine(string VariantId, int Quantity, decimal UnitPrice);

/// <summary>Kargo satırı ya da indirim: başlığı (indirimde kupon kodu) ve KDV dahil tutarı.</summary>
public sealed record ShopifyOrderCreateCharge(string Title, decimal Amount);

/// <summary>
/// Açılan sipariş. Id: Shopify kimliği (gid). Number: müşterinin gördüğü numara, "#" olmadan. CustomerId: siparişin müşterisi
/// (gid); müşterisiz açıldıysa null. Total: Shopify'ın hesapladığı toplam; okunamadıysa null.
/// </summary>
public sealed record ShopifyCreatedOrder(string Id, string Number, string? CustomerId, decimal? Total, string? FinancialStatus);

/// <summary>
/// Siparişin ödeme durumu. FinancialStatus / FulfillmentStatus: Shopify'ın <c>displayFinancialStatus</c> /
/// <c>displayFulfillmentStatus</c> kodları.
/// </summary>
public sealed record ShopifyOrderPaymentState(string? FinancialStatus, string? FulfillmentStatus, DateTimeOffset? CancelledAt);
