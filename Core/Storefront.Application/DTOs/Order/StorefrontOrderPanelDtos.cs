using System;
using System.Collections.Generic;
using Storefront.Application.DTOs.Customer;

namespace Storefront.Application.DTOs.Order;

/// <summary>Siparişin ya da taslağın satırı. Görsel ve ürün bağlantısı yalnız taslakta (sepette) doludur.</summary>
public record StorefrontOrderPanelLineResponse(
    string ProductName,
    string? VariantLabel,
    string? StockCode,
    string? ImageUrl,
    string? ProductUrl,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

// ══════════════════════════════════════════════════════════════════════════════
// Siparişler
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Panel: sohbetten onaylanan siparişler. Şirket istekte gelmez. Search: sipariş no, müşteri adı, telefon, e-posta, ürün.
/// Status: sent / sending / failed, boş hepsi. Tarihler sipariş tarihine göre Türkiye günüdür (bitiş dahil).
/// </summary>
public record StorefrontOrderListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Listedeki sipariş. SessionId siparişin verildiği sohbettir (Sohbetler ekranına bağlantı için).</summary>
public record StorefrontOrderListItemResponse(
    Guid Id,
    Guid SessionId,
    string Status,
    string? OrderNumber,
    string? CustomerName,
    string? CustomerPhone,
    int ItemCount,
    decimal GrandTotal,
    string CurrencyCode,
    string? PaymentMethodName,
    DateTime CreatedDate);

/// <summary>Arama ve tarihe uyan siparişlerin durumlara dağılımı (seçili durumdan bağımsız).</summary>
public record StorefrontOrderCountsResponse(int All, int Sent, int Sending, int Failed);

public record StorefrontOrderListResponse(
    IReadOnlyList<StorefrontOrderListItemResponse> Items,
    int TotalCount,
    StorefrontOrderCountsResponse Counts);

public record StorefrontOrderIdRequest(Guid Id);

/// <summary>Sipariş ayrıntısı. T.C. kimlik numarası dönmez.</summary>
public record StorefrontOrderDetailResponse(
    Guid Id,
    Guid SessionId,
    string Status,
    string? OrderNumber,
    string? CustomerName,
    string? CustomerPhone,
    string? CustomerEmail,
    StorefrontCustomerAddressResponse? ShippingAddress,
    string? PaymentMethodName,
    decimal ProductTotal,
    decimal ShippingTotal,
    decimal GrandTotal,
    string CurrencyCode,
    string? CustomerNote,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime? SentDate,
    IReadOnlyList<StorefrontOrderPanelLineResponse> Lines);

// ══════════════════════════════════════════════════════════════════════════════
// Taslak siparişler
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>Ziyaretçinin siparişi hangi adımda bıraktığı.</summary>
public static class StorefrontDraftOrderStages
{
    /// <summary>Yalnız sepete ürün ekledi.</summary>
    public const string Cart = "cart";
    /// <summary>Ad ve iletişim bilgilerini girdi; adres ya da ödeme eksik.</summary>
    public const string Info = "info";
    /// <summary>Adres ve ödeme de seçili; yalnız siparişi onaylamadı.</summary>
    public const string Confirm = "confirm";
}

/// <summary>
/// Panel: sepetinde ürün olan ama siparişe dönüşmemiş sohbetler. Search: müşteri adı, telefon, e-posta, ürün. Stage:
/// <see cref="StorefrontDraftOrderStages"/>, boş hepsi. Tarihler sepetin son değiştiği güne göredir (Türkiye, bitiş dahil).
/// </summary>
public record StorefrontDraftOrderListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Stage = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Listedeki taslak. Müşteri bilgisi girilmediyse CustomerName boştur, telefon sohbet başında girilendir. Total sepetteki
/// son okunan fiyatlarla hesaplanır. IsOnline: ziyaretçi şu an sitede, alışverişi sürüyor olabilir.
/// </summary>
public record StorefrontDraftOrderListItemResponse(
    Guid Id,
    Guid SessionId,
    string Stage,
    string? CustomerName,
    string? CustomerPhone,
    bool IsOnline,
    string ProductSummary,
    int ItemCount,
    decimal Total,
    string CurrencyCode,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Arama ve tarihe uyan taslakların adımlara dağılımı (seçili adımdan bağımsız).</summary>
public record StorefrontDraftOrderCountsResponse(int All, int Cart, int Info, int Confirm);

public record StorefrontDraftOrderListResponse(
    IReadOnlyList<StorefrontDraftOrderListItemResponse> Items,
    int TotalCount,
    StorefrontDraftOrderCountsResponse Counts);

public record StorefrontDraftOrderDetailResponse(
    Guid Id,
    Guid SessionId,
    string Stage,
    string? CustomerName,
    string? CustomerPhone,
    string? CustomerEmail,
    bool IsOnline,
    StorefrontCustomerAddressResponse? ShippingAddress,
    string? PaymentMethodName,
    decimal Total,
    string CurrencyCode,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    IReadOnlyList<StorefrontOrderPanelLineResponse> Lines);
