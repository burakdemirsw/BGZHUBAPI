using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

// ══════════════════════════════════════════════════════════════
// Sipariş (REST)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 sipariş (paket) listeleme parametreleri (GET /rest/delivery/v1/shipmentPackages).
/// </summary>
/// <param name="StartDate">Bu tarihten sonraki siparişler. Kind belirtilmemişse Türkiye saati (GMT+3) kabul edilir.</param>
/// <param name="EndDate">Bu tarihe kadarki siparişler. Yalnız biri verilirse n11 aralığı 15 güne tamamlar.</param>
/// <param name="OrderNumber">Sipariş numarası (tek değer).</param>
/// <param name="PackageId">Paket numarası (tek değer).</param>
/// <param name="Status">Created, Picking, Shipped, Cancelled, Delivered, Unpacked, UnSupplied (istek başına tek değer).</param>
/// <param name="OrderByDirection">ASC (eskiden yeniye) veya DESC (yeniden eskiye).</param>
/// <param name="IsSortByLastModifiedDate">true: son güncellenme tarihine göre, false/boş: oluşturulma tarihine göre sıralar.</param>
/// <param name="Sender">SELLER (varsayılan), N11 veya ALL.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu; en fazla 100.</param>
public sealed record N11OrderQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? OrderNumber = null,
    string? PackageId = null,
    string? Status = null,
    string? OrderByDirection = null,
    bool? IsSortByLastModifiedDate = null,
    string? Sender = null,
    int Page = 0,
    int Size = 100);

// ══════════════════════════════════════════════════════════════
// Ürün (REST)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 satıcı ürün sorgulama parametreleri (GET /ms/product-query). Tüm filtreler opsiyoneldir.
/// </summary>
/// <param name="Id">n11 ürün kodu.</param>
/// <param name="ProductMainId">Ürün grup (model) kodu.</param>
/// <param name="StockCode">Satıcı ürün (stok) kodu; tek değer.</param>
/// <param name="SaleStatus">On_Sale veya Out_Of_Stock.</param>
/// <param name="ProductStatus">Active, InCatalogApproval, Suspended, CatalogRejected, Prohibited, Unlisted, InApproval.</param>
/// <param name="BrandName">Marka adı.</param>
/// <param name="CategoryIds">Kategori id listesi.</param>
/// <param name="Sender">SELLER (varsayılan), N11 veya ALL.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu; varsayılan 20, en fazla 250.</param>
public sealed record N11ProductQuery(
    long? Id = null,
    string? ProductMainId = null,
    string? StockCode = null,
    string? SaleStatus = null,
    string? ProductStatus = null,
    string? BrandName = null,
    List<long>? CategoryIds = null,
    string? Sender = null,
    int Page = 0,
    int Size = 20);

/// <summary>
/// n11 fiyat/stok güncelleme isteği (POST /ms/product/tasks/price-stock-update). En fazla 1000 kalem.
/// </summary>
public sealed record N11PriceStockUpdateRequest(List<N11PriceStockItem>? Items = null);

/// <summary>
/// Tek bir SKU'nun güncellenecek alanları; gönderilmeyen alan değişmez. Fiyat güncellemesinde liste ve satış fiyatı birlikte gönderilir.
/// </summary>
/// <param name="StockCode">Satıcı stok kodu (zorunlu).</param>
/// <param name="ListPrice">Liste fiyatı; satış fiyatından küçük olamaz.</param>
/// <param name="SalePrice">Satış fiyatı.</param>
/// <param name="Quantity">Stok adedi.</param>
/// <param name="CurrencyType">TL, USD veya EUR.</param>
public sealed record N11PriceStockItem(
    string? StockCode = null,
    decimal? ListPrice = null,
    decimal? SalePrice = null,
    int? Quantity = null,
    string? CurrencyType = null);

/// <summary>
/// Ürün task sonucunu sorgulama parametreleri (POST /ms/product/task-details/page-query).
/// </summary>
/// <param name="TaskId">Fiyat/stok güncellemesinden dönen task id.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu; varsayılan 1000.</param>
public sealed record N11TaskDetailQuery(long? TaskId = null, int Page = 0, int Size = 1000);

/// <summary>
/// n11 kategori ağacında ada göre arama.
/// </summary>
/// <param name="Name">Kategori adında geçen metin (büyük/küçük harf duyarsız).</param>
/// <param name="IsLeafOnly">true ise yalnızca en alt kırılım (ürün yüklenebilen) kategoriler döner.</param>
/// <param name="MaxResults">Dönecek en fazla kategori sayısı; varsayılan 50.</param>
public sealed record N11CategorySearchQuery(string? Name = null, bool IsLeafOnly = true, int MaxResults = 50);

// ══════════════════════════════════════════════════════════════
// Ürün soru-cevap (SOAP ProductService)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 müşteri sorularını listeleme parametreleri (GetProductQuestionList). n11 bu listeyi dakikada bir kez verir.
/// </summary>
/// <param name="ProductId">n11 ürün kodu.</param>
/// <param name="BuyerEmail">Müşteri e-postası.</param>
/// <param name="Subject">Soru konusu.</param>
/// <param name="Status">OPEN (varsayılan) veya CLOSED.</param>
/// <param name="StartDate">Başlangıç tarihi; boşsa bitişten 7 gün öncesi.</param>
/// <param name="EndDate">Bitiş tarihi; boşsa bugün.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu; varsayılan 20, en fazla 100.</param>
public sealed record N11QuestionQuery(
    long? ProductId = null,
    string? BuyerEmail = null,
    string? Subject = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int Size = 20);

/// <summary>
/// Tek bir sorunun detayı (GetProductQuestionDetail).
/// </summary>
public sealed record N11QuestionDetailQuery(long? QuestionId = null);

/// <summary>
/// n11 müşteri sorusuna yanıt (SaveProductAnswer). Her soru bir kez yanıtlanır, ardından CLOSED olur.
/// </summary>
/// <param name="QuestionId">Soru id.</param>
/// <param name="Answer">Yanıt metni; 1-2048 karakter.</param>
public sealed record N11AnswerQuestionRequest(long? QuestionId = null, string? Answer = null);

// ══════════════════════════════════════════════════════════════
// İade (SOAP ReturnService)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// n11 iade taleplerini listeleme parametreleri (ClaimReturnList). Sayfa boyutu n11 tarafında sabit 20'dir.
/// </summary>
/// <param name="Status">REQUESTED (varsayılan), CANCELLED, DENIED, PENDING, PENDED, APPROVED, MANUAL_REFUND, ALL.</param>
/// <param name="Executer">BUYER, SELLER, OPERATOR, SYSTEM, SHIPMENT.</param>
/// <param name="SearchInfoType">BUYEREMAIL, RECIPIENTS, BUYERNAME, ORDERID, PRODUCTID; <paramref name="SearchQuery"/> ile birlikte kullanılır.</param>
/// <param name="SearchQuery">Aranan değer.</param>
/// <param name="Sender">SELLER (varsayılan), N11 veya ALL.</param>
/// <param name="StartDate">Talep başlangıç tarihi.</param>
/// <param name="EndDate">Talep bitiş tarihi.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
public sealed record N11ClaimQuery(
    string? Status = null,
    string? Executer = null,
    string? SearchInfoType = null,
    string? SearchQuery = null,
    string? Sender = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0);

/// <summary>
/// n11 iade talebini onaylama (ClaimReturnApprove).
/// </summary>
/// <param name="ClaimReturnId">İade talebi id.</param>
/// <param name="SplitQuantity">Parçalı onayda onaylanacak adet (opsiyonel).</param>
public sealed record N11ApproveClaimRequest(long? ClaimReturnId = null, string? SplitQuantity = null);

/// <summary>
/// n11 iade talebini reddetme (ClaimReturnDeny). Ret nedeni <c>ClaimReturnDenyReasonTypes</c> listesinden seçilir.
/// </summary>
public sealed record N11DenyClaimRequest(
    long? ClaimReturnId = null,
    long? DenyReasonId = null,
    string? DenyReasonNote = null,
    string? ReturnShipmentType = null,
    long? ShipmentCompanyId = null,
    string? TrackingNumber = null,
    string? DeliveryReceiptNumber = null,
    string? ImageFirstUrl = null,
    string? ImageSecondUrl = null,
    string? ImageThirdUrl = null,
    string? VideoUrl = null,
    string? SplitQuantity = null);

/// <summary>
/// n11 iade talebini erteleme (ClaimReturnPending). Erteleme nedeni <c>ClaimReturnPendingReasonTypes</c> listesinden seçilir.
/// </summary>
public sealed record N11PendClaimRequest(
    long? ClaimReturnId = null,
    long? PendingReasonId = null,
    int? PendingDayCount = null,
    string? PendingReasonNote = null);

// ══════════════════════════════════════════════════════════════
// Fatura linki (SOAP SellerInvoiceService)
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Siparişe fatura linki kaydetme (SaveLinkSellerInvoice). Sipariş başına tek aktif link vardır; yenisi eskisini ezer.
/// </summary>
/// <param name="OrderNumber">Sipariş numarası (zorunlu).</param>
/// <param name="Url">https, pdf/png/jpeg uzantılı, en fazla 2048 karakter.</param>
/// <param name="InvoiceNumber">Fatura numarası (3 alfanümerik + 13 rakam); e-ihracat siparişinde zorunlu.</param>
/// <param name="InvoiceDate">Fatura tarihi; e-ihracat siparişinde zorunlu.</param>
public sealed record N11InvoiceLinkRequest(
    string? OrderNumber = null,
    string? Url = null,
    string? InvoiceNumber = null,
    DateTime? InvoiceDate = null);

/// <summary>
/// n11faturam'da kesilmiş faturanın görüntüleme linkini üretip siparişe kaydeder.
/// </summary>
/// <param name="OrderNumber">Sipariş numarası (zorunlu).</param>
/// <param name="TaxNumber">Satıcının VKN veya TCKN'si.</param>
/// <param name="InvoiceUuid">n11faturam <c>SendInvoiceData</c> yanıtındaki fatura UUID'si.</param>
/// <param name="IsEInvoice">true: e-fatura (outinvoice), false: e-arşiv (arcinv).</param>
/// <param name="InvoiceNumber">Fatura numarası; e-ihracat siparişinde zorunlu.</param>
/// <param name="InvoiceDate">Fatura tarihi; e-ihracat siparişinde zorunlu.</param>
public sealed record N11FaturamInvoiceLinkRequest(
    string? OrderNumber = null,
    string? TaxNumber = null,
    string? InvoiceUuid = null,
    bool IsEInvoice = false,
    string? InvoiceNumber = null,
    DateTime? InvoiceDate = null);
