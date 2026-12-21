using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.ProductAlert;

/// <summary>Haberin türü.</summary>
public static class StorefrontProductAlertTypes
{
    /// <summary>"Gelince haber ver" (varsayılan).</summary>
    public const string Stock = "stock";
    /// <summary>"Fiyatı düşünce haber ver".</summary>
    public const string Price = "price";
}

/// <summary>Panelde görünen durum.</summary>
public static class StorefrontProductAlertPanelStatuses
{
    /// <summary>Haber bekleniyor; süzgeçte haberi o an gönderilenler de buradadır.</summary>
    public const string Waiting = "waiting";
    /// <summary>Haber (SMS / e-posta) şu an gönderiliyor (yalnız satırda döner).</summary>
    public const string Sending = "sending";
    public const string Sent = "sent";
    public const string Failed = "failed";
    /// <summary>Süresi doldu; haber verilmedi.</summary>
    public const string Expired = "expired";
}

/// <summary>
/// Panel: ziyaretçilerin haber istekleri. Type: <see cref="StorefrontProductAlertTypes"/>. Search: ürün adı, telefon, e-posta,
/// müşteri adı. Status: <see cref="StorefrontProductAlertPanelStatuses"/>, boş hepsi. Tarihler isteğin bırakıldığı güne göredir
/// (Türkiye, bitiş dahil).
/// </summary>
public record StorefrontProductAlertListRequest(
    string? Type = null,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Listedeki istek. VariantLabel yalnız stok haberinde; BasePrice (istek anındaki fiyat), SentPrice (SMS'te / e-postada yazılan
/// fiyat) ve CurrencyCode yalnız fiyat haberinde dolar. Haber SMS ile gidecekse CustomerPhone ("05321234567"), e-postayla
/// gidecekse CustomerEmail doludur. ErrorMessage son gönderim denemesinin hatasıdır.
/// </summary>
public record StorefrontProductAlertListItemResponse(
    Guid Id,
    Guid SessionId,
    string ProductName,
    string? ProductUrl,
    string? ImageUrl,
    string? VariantLabel,
    decimal? BasePrice,
    decimal? SentPrice,
    string? CurrencyCode,
    string? CustomerName,
    string? CustomerPhone,
    string? CustomerEmail,
    string Status,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime? SentDate,
    DateTime ExpireDate);

/// <summary>Arama ve tarihe uyan isteklerin durumlara dağılımı (seçili durumdan bağımsız).</summary>
public record StorefrontProductAlertCountsResponse(int All, int Waiting, int Sent, int Failed, int Expired);

public record StorefrontProductAlertListResponse(
    IReadOnlyList<StorefrontProductAlertListItemResponse> Items,
    int TotalCount,
    StorefrontProductAlertCountsResponse Counts);

/// <summary>Panel: haber bekleyen ürünlerin özeti; yalnız bekleyen istekler sayılır. Alanlar liste isteğindeki gibidir.</summary>
public record StorefrontProductAlertProductListRequest(
    string? Type = null,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Ürünün bir seçeneğini (beden, renk) bekleyen kişi sayısı.</summary>
public record StorefrontProductAlertVariantResponse(string? Label, int PersonCount);

/// <summary>
/// Haber beklenen ürün. PersonCount farklı numara / e-posta sayısıdır. Variants yalnız stok haberinde dolar. TotalStock, MinPrice ve
/// IsActive son taramadaki değerlerdir; ürün dizinde yoksa null döner.
/// </summary>
public record StorefrontProductAlertProductResponse(
    string ExternalProductId,
    string ProductName,
    string? ProductUrl,
    string? ImageUrl,
    int PersonCount,
    IReadOnlyList<StorefrontProductAlertVariantResponse> Variants,
    decimal? TotalStock,
    decimal? MinPrice,
    string? CurrencyCode,
    bool? IsActive,
    DateTime FirstRequestDate,
    DateTime LastRequestDate);

public record StorefrontProductAlertProductListResponse(
    IReadOnlyList<StorefrontProductAlertProductResponse> Items,
    int TotalCount);
