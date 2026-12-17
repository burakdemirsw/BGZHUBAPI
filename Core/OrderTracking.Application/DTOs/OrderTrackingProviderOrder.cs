using System;
using System.Collections.Generic;
using System.Globalization;

namespace OrderTracking.Application.DTOs;

/// <summary>
/// Siparişin iade kuralları açısından durumu. Her sağlayıcı kendi durum kodlarını / adlarını bu
/// sınıflara indirger; iade uygunluğu (<c>OrderTrackingService</c>) yalnızca bunu okur.
/// </summary>
public enum OrderTrackingOrderState
{
    /// <summary>Sipariş alındı, henüz hazırlanmaya / gönderilmeye başlanmadı — iade edilecek bir şey yok.</summary>
    Received,

    /// <summary>
    /// Hazırlanıyor, kargoda vb.; teslim edilmedi ama iade talebi açılabilir (kapıda ödeme ve şirketin teslimat şartı
    /// — <c>return_claim_requires_delivery</c> — hariç).
    /// </summary>
    InProgress,

    /// <summary>Teslim edildi.</summary>
    Delivered,

    /// <summary>İptal edildi (kısmi iptal dahil).</summary>
    Cancelled,

    /// <summary>Siparişin iadesi sağlayıcıda zaten yapıldı.</summary>
    Refunded,

    /// <summary>
    /// Siparişe (tamamına ya da bir kısmına) iade talebi alındı. Talep edilmemiş ürünler için yeni talep açılabilir;
    /// kapıda ödemeli siparişte ilk talep teslimattan sonra açıldığı için teslim edilmiş sayılır.
    /// </summary>
    ReturnRequested
}

/// <summary>
/// Sağlayıcıdan (Ticimax, ikas ...) okunan siparişin sağlayıcıdan bağımsız hali. Sipariş takip ekranı,
/// iade talebi ve sipariş gönderisi bu modelle çalışır; sağlayıcıya özgü alan adları ve kurallar
/// <c>IOrderTrackingOrderProvider</c> implementasyonlarında kalır.
///
/// **Maskelenmemiştir**: müşteri adı, telefon ve adres olduğu gibi taşınır. Müşteriye açık uçlara
/// doğrudan döndürülmez; maskeleme <c>OrderTrackingService</c>'tedir.
/// </summary>
/// <param name="OrderNumber">Sağlayıcıdaki sipariş numarası; sağlayıcı boş dönerse istekteki numara.</param>
/// <param name="CustomerName">Üye / müşteri adı soyadı (teslimat alıcısı değil).</param>
/// <param name="State">İade kurallarında kullanılan durum sınıfı.</param>
/// <param name="StatusCode">Sağlayıcının durum kodu; sayısal kodu olmayan sağlayıcıda <see cref="State"/>'in sırası.</param>
/// <param name="StatusName">Müşteriye gösterilen durum adı.</param>
/// <param name="TotalAmount">Ödenecek genel toplam (KDV, kargo, indirim ve ek kalemler dahil).</param>
/// <param name="TotalAmountExcludingVat">KDV hariç ürün toplamı.</param>
/// <param name="Payment">Siparişin esas (tahsil edilen) ödemesi; ödeme satırı yoksa null.</param>
/// <param name="CashOnDelivery">Sipariş kapıda ödemeliyse tahsilat bilgisi, değilse null.</param>
/// <param name="CargoCompanyCode">
/// Sitedeki kargo firmasının kimliği (Ticimax KargoFirmaID); Kargo Eşleme (<c>ISiteCargoMappingReader</c>) bununla yapılır.
/// Sağlayıcı vermiyorsa null.
/// </param>
/// <param name="StatusKey">
/// Sağlayıcının durum kodu, metin olarak (ikas <c>UNFULFILLED</c>); sayısal kodu olan sağlayıcıda (Ticimax) null kalır. Durumu
/// ayırt ederken <see cref="ResolvedStatusKey"/> okunur.
/// </param>
/// <param name="IsMarketplace">Sipariş siteye bir pazaryerinden aktarıldı; sağlayıcı bildirmiyorsa false.</param>
/// <param name="IsPaymentApproved">
/// Siparişin onaylanmış bir ödemesi var (kapıda ödeme dahil): Ticimax'te durumu "ön sipariş" olan siparişin ödemesi tamamlanmış
/// olabilir, mağaza henüz onaylamamıştır. Sağlayıcı bildirmiyorsa false.
/// </param>
public sealed record OrderTrackingProviderOrder(
    string OrderNumber,
    string? CustomerName,
    string? CustomerEmail,
    DateTime? OrderDate,
    OrderTrackingOrderState State,
    int StatusCode,
    string? StatusName,
    string? CargoCompanyName,
    string? CargoTrackingNumber,
    string? CargoTrackingLink,
    string? InvoiceNumber,
    DateTime? InvoiceDate,
    string? InvoiceUrl,
    double TotalAmount,
    double TotalAmountExcludingVat,
    double TotalVat,
    double CargoAmount,
    OrderTrackingProviderPayment? Payment,
    OrderTrackingCashOnDelivery? CashOnDelivery,
    string? OrderNote,
    OrderTrackingProviderAddress? DeliveryAddress,
    List<OrderTrackingProviderItem> Items,
    string? CargoCompanyCode = null,
    string? StatusKey = null,
    bool IsMarketplace = false,
    bool IsPaymentApproved = false)
{
    /// <summary>Siparişin sağlayıcıdaki durumu: metin kodu, yoksa sayısal kodu.</summary>
    public string ResolvedStatusKey => StatusKey ?? StatusCode.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Siparişin esas ödemesi.</summary>
/// <param name="TypeCode">İade sınıfı (<see cref="OrderTrackingPaymentTypeCodes"/>); tanımsız ödeme tipinde null.</param>
/// <param name="ProviderTypeCode">Sağlayıcının sayısal ödeme tipi kodu; sayısal kodu olmayan sağlayıcıda null.</param>
/// <param name="Name">Müşteriye gösterilen ödeme tipi adı.</param>
public sealed record OrderTrackingProviderPayment(
    string? TypeCode,
    int? ProviderTypeCode,
    string? Name);

/// <summary>Kapıda ödemeli siparişin tahsilat bilgisi.</summary>
/// <param name="IsCash">Tüm kapıda ödemeler nakitse true, kartlaysa false; karışık ya da bilinmiyorsa null.</param>
/// <param name="Amount">Kapıda tahsil edilecek tutar.</param>
public sealed record OrderTrackingCashOnDelivery(
    bool? IsCash,
    decimal Amount);

/// <summary>Teslimat adresi (maskelenmemiş).</summary>
/// <param name="Town">Ekranda il / ilçe yanında gösterilen semt.</param>
/// <param name="Neighborhood">Kargo firmasına giden mahalle / semt.</param>
/// <param name="FullAddress">Kargo firmasına giden açık adres (il / ilçe hariç).</param>
public sealed record OrderTrackingProviderAddress(
    string? RecipientName,
    string? Phone,
    string? City,
    string? District,
    string? Town,
    string? Neighborhood,
    string? FullAddress,
    string? PostalCode);

/// <summary>
/// Sipariş satırı. Tutarlar <b>birim</b> bazındadır; satır toplamı ve yuvarlama sipariş takip servisinde yapılır.
/// </summary>
/// <param name="LineId">Sağlayıcıdaki satır kimliği; iade talebi satırı buna (<c>ExternalClaimLineId</c>) bağlanır.</param>
/// <param name="Quantity">Siparişteki adet.</param>
/// <param name="ReturnableBaseQuantity">
/// İade edilebilecek en fazla adet (talep edilmiş adet düşülmeden): satın alınan adedin tam kısmı; satır
/// sağlayıcıda iptal / iade edildiyse 0.
/// </param>
/// <param name="UnitPriceExcludingVat">KDV hariç birim fiyat.</param>
/// <param name="UnitVat">Birim KDV tutarı.</param>
/// <param name="VatRate">KDV oranı (yüzde).</param>
/// <param name="StatusCode">Sağlayıcının satır durum kodu.</param>
/// <param name="Options">Varyant / ek seçenek metinleri (renk, beden ...).</param>
/// <param name="ExternalProductId">Ürünün sitedeki numarası (Ticimax ürün kartı, ikas ürünü); sağlayıcı vermiyorsa null.</param>
public sealed record OrderTrackingProviderItem(
    string LineId,
    string? ProductName,
    string? StockCode,
    string? Barcode,
    double Quantity,
    int ReturnableBaseQuantity,
    double UnitPriceExcludingVat,
    double UnitVat,
    double VatRate,
    string? ImageUrl,
    int StatusCode,
    string? StatusName,
    List<string> Options,
    string? ExternalProductId = null);
