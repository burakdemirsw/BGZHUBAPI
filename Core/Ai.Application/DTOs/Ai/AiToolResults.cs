using System;
using System.Collections.Generic;
using Ai.Application.Services;

namespace Ai.Application.DTOs.Ai;

// ══════════════════════════════════════════════════════════════════════════════
// AI TOOL RESULTS - Tool call sonuç modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Genel tool sonucu.
/// </summary>
public record ToolResult(bool Success, string Message);

/// <summary>
/// ID içeren tool sonucu.
/// </summary>
public record ToolResultWithId(bool Success, string Message, Guid? Id);

/// <summary>
/// Sipariş oluşturma sonucu.
/// </summary>
public record CreateOrderToolResult(bool Success, string Message, Guid? OrderId, string[]? RequiredTools);

/// <summary>
/// Sipariş tamamlama sonucu.
/// </summary>
public record CompleteOrderToolResult(bool Success, string Message, Guid? OrderId, bool CanSendToTicimax);

/// <summary>
/// Ticimax sipariş gönderme sonucu.
/// </summary>
public record TicimaxSendOrderToolResult(bool Success, string Message, int? TicimaxOrderId, string? TicimaxOrderNo, string[]? RequiredTools);

/// <summary>
/// Tek adımda sipariş işleme sonucu.
/// </summary>
public record ProcessOrderToolResult(bool Success, string Message, Guid? OrderId, string? TicimaxOrderNo);

/// <summary>
/// Konuşma notu ekleme sonucu.
/// </summary>
public record AddConversationNoteToolResult(bool Success, string Message, Guid? NoteId, Guid? CustomerDescriptionId);

/// <summary>
/// Konuşmayı insana devretme sonucu.
/// </summary>
public record EscalateToHumanToolResult(bool Success, string Message);

// ══════════════════════════════════════════════════════════════════════════════
// PREVIEW ORDER RESULTS - Sipariş önizleme sonuç modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Sipariş önizleme sonucu.
/// </summary>
public record PreviewOrderToolResult(
    bool Success,
    string? Message,
    PreviewOrderSummary? Summary);

/// <summary>
/// Sipariş özet bilgisi.
/// </summary>
public record PreviewOrderSummary(
    PreviewCustomerInfo Customer,
    PreviewAddressInfo? DeliveryAddress,
    string PaymentType,
    string CurrencyCode,
    List<PreviewOrderLineItem> Items,
    decimal SubTotal,
    decimal TotalDiscount,
    decimal TotalTax,
    decimal GrandTotal);

/// <summary>
/// Önizleme müşteri bilgisi.
/// </summary>
public record PreviewCustomerInfo(
    string? FirstName,
    string? LastName,
    string? Phone,
    string? Email,
    string? PlatformUsername);

/// <summary>
/// Önizleme adres bilgisi.
/// </summary>
public record PreviewAddressInfo(
    Guid AddressId,
    string? CityName,
    string? DistrictName,
    string? AddressLine,
    string? PostalCode);

/// <summary>
/// Önizleme sipariş satırı.
/// </summary>
public record PreviewOrderLineItem(
    string? ProductId,
    string? Barcode,
    string? Name,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountRate,
    decimal DiscountTotal,
    decimal TaxRate,
    decimal TaxTotal,
    decimal LineTotal,
    int AvailableStock,
    bool InStock);

// ══════════════════════════════════════════════════════════════════════════════
// CUSTOMER DATA ITEMS - get_customer tool sonuç modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Müşteri açıklama bilgisi.
/// </summary>
public record CustomerDescriptionItem(Guid Id, string LangCode, string FirstName, string? LastName, string? Description);

/// <summary>
/// Müşteri iletişim bilgisi.
/// </summary>
public record CustomerContactItem(Guid Id, Guid ContactTypeId, string ContactTypeName, string Value, bool IsDefault);

/// <summary>
/// Müşteri adres bilgisi.
/// </summary>
public record CustomerAddressItem(
    Guid Id, Guid AddressTypeId, string AddressTypeName,
    Guid CountryId, string CountryName,
    Guid CityId, string CityName,
    Guid? DistrictId, string? DistrictName,
    string AddressLine, string? PostalCode, bool IsDefault);

/// <summary>
/// Entegrasyon müşteri bilgisi.
/// </summary>
public record IntegrationCustomerItem(Guid Id, Guid IntegrationUserId, string CreatedUserId);

/// <summary>
/// Müşteri tüm bilgileri.
/// </summary>
public record GetCustomerData(
    Guid CustomerId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    List<CustomerDescriptionItem> Descriptions,
    List<CustomerContactItem> Contacts,
    List<CustomerAddressItem> Addresses,
    List<IntegrationCustomerItem> IntegrationCustomers);

/// <summary>
/// get_customer tool sonucu.
/// </summary>
public record GetCustomerToolResult(bool Success, string Message, GetCustomerData? Data);

// ══════════════════════════════════════════════════════════════════════════════
// IMAGE SEARCH RESULTS - Görsel arama sonuç modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Görsel arama sonucu.
/// </summary>
public record ImageSearchToolResult(
    bool Success,
    string? Error,
    List<ScoredProductItem>? Products,
    string? Message);

/// <summary>
/// Benzer ürün öneri sonucu.
/// </summary>
public record SimilarProductsToolResult(
    bool Success,
    string? Error,
    List<ProductSearchItem>? Products,
    string? Message);

/// <summary>
/// Benzerlik skorlu ürün.
/// </summary>
public record ScoredProductItem(
    ProductSearchItem Product,
    float Similarity);

// ══════════════════════════════════════════════════════════════════════════════
// TRENDYOL TOOL RESULTS - Trendyol entegrasyon tool sonuç modelleri
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Trendyol ürün arama sonucunda dönen tek ürün bilgisi.
/// </summary>
public record TrendyolProductSearchResultItem(
    string? ProductMainId,
    long ProductCode,
    string? Title,
    string? Barcode,
    string? StockCode,
    string? Brand,
    string? CategoryName,
    string? Color,
    string? Size,
    double ListPrice,
    double SalePrice,
    int Quantity,
    int VatRate,
    bool Onsale,
    string? ImageUrl,
    string? ProductUrl,
    List<string>? AdditionalImages);

/// <summary>
/// Trendyol ürün arama tool sonucu.
/// </summary>
public record TrendyolProductSearchToolResult(
    bool Success,
    string? Error,
    List<TrendyolProductSearchResultItem>? Products,
    string? Message);
