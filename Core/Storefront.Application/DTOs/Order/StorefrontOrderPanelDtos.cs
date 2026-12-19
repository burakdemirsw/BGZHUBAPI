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
/// Panel: sohbetten onaylanan siparişler ve sohbette kartla ödemeyi seçip sitede ödeyenlerin siparişleri. Şirket istekte gelmez.
/// Search: sipariş no, müşteri adı, telefon, e-posta, ürün. Status: sent / sending / failed / site_paid
/// (<see cref="StorefrontPlacedOrderStatuses"/>), boş hepsi. Tarihler sipariş tarihine göre Türkiye günüdür (bitiş dahil).
/// </summary>
public record StorefrontOrderListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Listedeki sipariş. SessionId siparişin verildiği sohbettir (Sohbetler ekranına bağlantı için). CardPaymentStatus kart
/// ödemesinin sohbette alındığı dönemde kartla ödendiyse ve sitede kartla ödenen siparişte doludur: paid / test
/// (<see cref="StorefrontCardPaymentStatuses"/>). CancelStatus müşteri siparişi sohbetten iptal ettiyse doludur: cancelled /
/// requested (<see cref="StorefrontOrderCancellationStatuses"/>). Status site_paid ise Id sitedeki siparişin eşleşme kaydıdır,
/// ayrıntısı aynı uçtan okunur. ChannelCode sipariş sosyal medyadan (Sosyal Medya AI Asistanı) verildiyse kanaldır ("instagram");
/// o zaman SessionId Sohbetler'deki mesajın kimliğidir.
/// </summary>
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
    DateTime CreatedDate,
    string? CardPaymentStatus = null,
    string? CancelStatus = null,
    string? ChannelCode = null);

/// <summary>Siparişler ekranındaki durum adları; ilk üçü sohbetten verilen siparişin siteye iletilme sonucudur.</summary>
public static class StorefrontPlacedOrderStatuses
{
    public const string Sent = "sent";
    public const string Sending = "sending";
    public const string Failed = "failed";
    /// <summary>
    /// Ziyaretçi sohbette kartla ödemeyi seçti, siparişi sitenin ödeme sayfasında ödeyip verdi; siparişi site aldı (bkz.
    /// StorefrontSiteCardOrderReader).
    /// </summary>
    public const string SitePaid = "site_paid";
}

/// <summary>Siparişin kartlı ödemesinin ekrandaki durumu.</summary>
public static class StorefrontCardPaymentStatuses
{
    public const string Pending = "pending";
    public const string Paid = "paid";
    /// <summary>Deneme ödemesi: para çekilmedi.</summary>
    public const string Test = "test";
    public const string Failed = "failed";
}

/// <summary>
/// Siparişin kartla ödeme denemesi. Reference PayTR'deki sipariş numarasıdır (merchant_oid); mağaza ödemeyi PayTR panelinde
/// bununla bulur. PaidAmount taksit farkı eklendiyse Amount'tan büyüktür.
/// </summary>
public record StorefrontOrderPaymentResponse(
    string Status,
    string Reference,
    decimal Amount,
    decimal? PaidAmount,
    string CurrencyCode,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime? PaidDate);

/// <summary>Arama ve tarihe uyan siparişlerin durumlara dağılımı (seçili durumdan bağımsız); SitePaid sitede kartla ödenenlerdir, All'a dahildir.</summary>
public record StorefrontOrderCountsResponse(int All, int Sent, int Sending, int Failed, int SitePaid = 0);

public record StorefrontOrderListResponse(
    IReadOnlyList<StorefrontOrderListItemResponse> Items,
    int TotalCount,
    StorefrontOrderCountsResponse Counts);

public record StorefrontOrderIdRequest(Guid Id);

/// <summary>
/// Sipariş ayrıntısı. T.C. kimlik numarası dönmez. PaymentFee kapıda ödeme ücretidir, GrandTotal'e dahildir; DiscountTotal CouponCode
/// kuponunun indirimidir, düşülmüştür. ChannelCode: sipariş sosyal medyadan verildiyse kanalı (listedeki gibi).
/// </summary>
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
    decimal PaymentFee,
    decimal GrandTotal,
    string CurrencyCode,
    string? CustomerNote,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime? SentDate,
    IReadOnlyList<StorefrontOrderPanelLineResponse> Lines,
    IReadOnlyList<StorefrontOrderPaymentResponse> Payments,
    decimal DiscountTotal,
    string? CouponCode,
    string? ChannelCode = null);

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
    /// <summary>Kartla ödemeyi seçti ve sitenin ödeme sayfasına geçti; siparişi orada verdiyse sohbet bunu bilmez.</summary>
    public const string Payment = "payment";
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
/// son okunan fiyatlarla hesaplanır. IsOnline: ziyaretçi şu an sitede, alışverişi sürüyor olabilir. Reminder: sepetin
/// hatırlatma SMS'i; sırası gelmediyse ya da müşteri izin vermediyse null. ChannelCode: sepet sosyal medya mesajlaşmasında açıldıysa
/// kanalı (SessionId o zaman Sohbetler'deki mesajın kimliğidir).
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
    DateTime UpdatedDate,
    StorefrontCartReminderResponse? Reminder = null,
    string? ChannelCode = null);

/// <summary>
/// Yarım kalan sepetin hatırlatma SMS'i. Status: sending / sent / failed / skipped. OpenedDate: müşteri SMS'teki bağlantıyla
/// sepetine döndü. Note: gönderilemediyse ya da gönderilmediyse nedeni.
/// </summary>
public record StorefrontCartReminderResponse(string Status, DateTime Date, DateTime? OpenedDate, string? Note);

/// <summary>Arama ve tarihe uyan taslakların adımlara dağılımı (seçili adımdan bağımsız).</summary>
public record StorefrontDraftOrderCountsResponse(int All, int Cart, int Info, int Confirm, int Payment);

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
    IReadOnlyList<StorefrontOrderPanelLineResponse> Lines,
    StorefrontCartReminderResponse? Reminder = null,
    string? ChannelCode = null);
