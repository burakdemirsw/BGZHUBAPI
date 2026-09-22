using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti ürün listeleme parametreleri (GET /Products).
/// </summary>
/// <param name="ProductStatus">2 Onay Bekleyen, 3 Satışta, 4 Reddedilen, 5 Satışa Kapalı, 7 Stoğu Tükenen, 8 Kilitli.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="PageSize">Sayfa boyutu; en fazla 60.</param>
/// <param name="SortMethod">
/// 1 NameAscending, 2 NameDescending, 3 StockAscending, 4 StockDescending, 5 PriceAscending, 6 PriceDescending,
/// 7 CreatedDateAscending, 8 CreatedDateDescending.
/// </param>
/// <param name="StockCode">Tedarikçi varyant kodu.</param>
/// <param name="VariantName">Varyant adı.</param>
public sealed record CicekSepetiProductQuery(
    int? ProductStatus = null,
    int Page = 1,
    int PageSize = 60,
    int? SortMethod = null,
    string? StockCode = null,
    string? VariantName = null);

/// <summary>
/// Çiçeksepeti stok ve fiyat güncelleme isteği (PUT /Products/price-and-stock). Tek istekte en fazla 200 kalem.
/// İstek kuyruğa alınır; sonuç dönen batchId ile <see cref="CicekSepetiBatchStatusQuery"/> üzerinden izlenir.
/// </summary>
/// <param name="Items">Güncellenecek varyantlar.</param>
public sealed record CicekSepetiUpdatePriceAndStockRequest(IReadOnlyList<CicekSepetiPriceAndStockItem>? Items = null);

/// <summary>
/// Stok ve fiyat güncelleme kalemi. StockCode zorunludur; StockQuantity veya SalesPrice'tan en az biri verilmelidir.
/// ListPrice tek başına güncellenemez, SalesPrice ile birlikte gönderilir.
/// </summary>
/// <param name="StockCode">Tedarikçi varyant kodu.</param>
/// <param name="StockQuantity">Stok adedi.</param>
/// <param name="ListPrice">Üstü çizili fiyat; mevzuat gereği son 30 günün en düşük satış fiyatı olmalıdır.</param>
/// <param name="SalesPrice">Satış fiyatı; mevcut fiyatın %50'sinin altına tek seferde indirilemez.</param>
public sealed record CicekSepetiPriceAndStockItem(
    string? StockCode = null,
    int? StockQuantity = null,
    decimal? ListPrice = null,
    decimal? SalesPrice = null);

/// <summary>
/// Çiçeksepeti ürün işlemleri kontrolü (GET /Products/batch-status/{batchId}).
/// </summary>
/// <param name="BatchId">Ürün yükleme / güncelleme / stok-fiyat isteğinin döndürdüğü batchId.</param>
public sealed record CicekSepetiBatchStatusQuery(string? BatchId = null);
