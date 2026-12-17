using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax sipariş arama (AI Sohbet). <see cref="TicimaxOrderQuery"/>'den farklı olarak duruma ve üyeye göre süzer ve servis
/// hatasını yutmaz. Tarihler Türkiye saatidir.
/// </summary>
/// <param name="Status">Sipariş durumu (WebSiparisDurumlari değeri); boşsa tüm durumlar.</param>
/// <param name="CustomerId">Ticimax üye ID'si; boşsa tüm üyeler.</param>
/// <param name="IncludeItems">true ise ürün ve ödeme satırları da getirilir (yavaştır).</param>
/// <param name="OrderNumber">Sipariş numarası; boşsa bütün siparişler.</param>
/// <param name="OnlyIncompletePayment">true ise yalnız ödemesi tamamlanmamış siparişler istenir (OdemeTamamlandi = 0).</param>
public sealed record TicimaxOrderSearchQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int? Status = null,
    int? CustomerId = null,
    bool IncludeItems = false,
    int Page = 1,
    int PageSize = 25,
    string? OrderNumber = null,
    bool OnlyIncompletePayment = false);

/// <summary>
/// Sitede açılan sipariş.
/// </summary>
public sealed record TicimaxSavedOrder(int Id, string OrderNumber);

/// <summary>
/// Ticimax iade / iptal ödemeleri sorgusu (SelectIadeOdeme). Filtrelerin hepsi opsiyoneldir.
/// </summary>
public sealed record TicimaxRefundPaymentQuery(
    int? OrderId = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Ticimax sipariş durumu güncelleme (SetSiparisDurum). OrderId ya da OrderNumber zorunludur; numara verilirse ID
/// siparişten okunur.
/// </summary>
/// <param name="Status">Yeni durum: WebSiparisDurumlari adı (örn. KargoyaVerildi).</param>
/// <param name="NotifyCustomer">true ise Ticimax müşteriye durum e-postası gönderir.</param>
public sealed record TicimaxUpdateOrderStatusRequest(
    int? OrderId = null,
    string? OrderNumber = null,
    string? Status = null,
    string? TrackingNumber = null,
    string? TrackingLink = null,
    bool NotifyCustomer = false);

/// <summary>
/// Sipariş durumu güncellemesinin sonucu. Durumlar WebSiparisDurumlari adıdır.
/// </summary>
public sealed record TicimaxOrderStatusUpdateResult(
    int OrderId,
    string? OrderNumber,
    string? PreviousStatus,
    string Status,
    bool CustomerNotified);

/// <summary>
/// Stoğu güncellenecek varyasyon: barkod ya da ürün (stok) kodu ile bulunur. Quantity eklenecek miktar değil, yeni toplam
/// stoktur.
/// </summary>
public sealed record TicimaxStockUpdateItem(
    string? Barcode = null,
    string? ProductCode = null,
    double? Quantity = null);

/// <summary>
/// Ticimax stok güncelleme isteği (StokAdediGuncelle).
/// </summary>
public sealed record TicimaxUpdateStockRequest(List<TicimaxStockUpdateItem>? Items = null);

/// <summary>
/// Bir varyasyonun stok güncelleme sonucu. CurrentQuantity güncellemeden sonra Ticimax'tan yeniden okunan değerdir;
/// IsApplied yeni değerin yazıldığını gösterir.
/// </summary>
public sealed record TicimaxStockUpdateResult(
    int VariantId,
    string? ProductName,
    string? ProductCode,
    string? Barcode,
    double PreviousQuantity,
    double RequestedQuantity,
    double? CurrentQuantity,
    bool IsApplied);
