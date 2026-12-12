using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Stoğu değişecek varyant. Quantity eklenecek miktar değil, depodaki yeni toplam stoktur.
/// </summary>
/// <param name="Code">Barkod ya da ürün kodu (SKU); tek varyantla eşleşmelidir.</param>
/// <param name="StockLocationId">Depo; mağazada tek depo varsa boş bırakılabilir.</param>
public sealed record IkasStockChangeItem(string? Code = null, string? StockLocationId = null, decimal? Quantity = null);

/// <summary>
/// Barkod / ürün kodu bazlı İkas stok değiştirme isteği.
/// </summary>
public sealed record IkasStockChangeRequest(List<IkasStockChangeItem>? Items = null);

/// <summary>
/// Bir varyantın depo stoğundaki değişiklik. IsAccepted İkas'ın kaydı kabul ettiğini gösterir.
/// </summary>
public sealed record IkasStockChangeResult(
    string ProductName,
    string? Sku,
    string Code,
    string? StockLocationName,
    decimal PreviousQuantity,
    decimal NewQuantity,
    bool IsAccepted);

/// <summary>
/// Fiyatı değişecek varyant. Verilmeyen alan mevcut değerinde kalır; indirimi kaldırmak için RemoveDiscount kullanılır.
/// </summary>
public sealed record IkasPriceChangeItem(
    string? Code = null,
    decimal? SellPrice = null,
    decimal? DiscountPrice = null,
    bool RemoveDiscount = false);

/// <summary>
/// Barkod / ürün kodu bazlı İkas fiyat değiştirme isteği (mağazanın varsayılan fiyat listesi).
/// </summary>
public sealed record IkasPriceChangeRequest(List<IkasPriceChangeItem>? Items = null);

/// <summary>
/// Bir varyantın fiyat değişikliği. IsAccepted İkas'ın kaydı kabul ettiğini gösterir.
/// </summary>
public sealed record IkasPriceChangeResult(
    string ProductName,
    string? Sku,
    string Code,
    string? Currency,
    decimal? PreviousSellPrice,
    decimal? PreviousDiscountPrice,
    decimal NewSellPrice,
    decimal? NewDiscountPrice,
    bool IsAccepted);

/// <summary>
/// Siparişi kargoya verme isteği. NotifyCustomer true ise İkas müşteriye bildirim gönderir.
/// </summary>
public sealed record IkasFulfillOrderRequest(
    string? OrderNumber = null,
    string? CargoCompany = null,
    string? TrackingNumber = null,
    string? TrackingLink = null,
    bool NotifyCustomer = false);

/// <summary>
/// Var olan paketin durum güncellemesi. Siparişte tek paket varsa PackageNumber boş bırakılabilir.
/// </summary>
public sealed record IkasUpdatePackageStatusRequest(
    string? OrderNumber = null,
    string? PackageNumber = null,
    string? Status = null,
    string? CargoCompany = null,
    string? TrackingNumber = null,
    string? TrackingLink = null,
    bool NotifyCustomer = false);

/// <summary>
/// Gönderim işleminden sonra İkas'ın döndürdüğü sipariş durumu. IsConfirmed false ise istek hatasız gitmiş, ancak İkas
/// siparişin yeni hâlini döndürmemiştir.
/// </summary>
public sealed record IkasShipmentResult(
    string OrderNumber,
    string? OrderPackageStatus,
    List<IkasShipmentPackage> Packages,
    bool IsConfirmed);

public sealed record IkasShipmentPackage(
    string? PackageNumber,
    string? Status,
    string? CargoCompany,
    string? TrackingNumber,
    string? TrackingLink);
