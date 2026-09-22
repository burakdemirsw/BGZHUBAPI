using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Beymen ürün listeleme parametreleri (GET /products). Filtre verilmezse tüm ürünler sayfalı döner.
/// </summary>
/// <param name="Barcode">Varyant barkodu.</param>
/// <param name="ModelCode">Model kodu; aynı modelin tüm renk/beden varyantlarını getirir.</param>
/// <param name="StockCode">Satıcı stok kodu.</param>
/// <param name="Status">OnSale, NotOnSale, OutOfStock, WaitingBeymenApproval, WaitingRevised, NotSelectedBeymen.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu (1-100).</param>
public sealed record BeymenProductQuery(
    string? Barcode = null,
    string? ModelCode = null,
    string? StockCode = null,
    string? Status = null,
    int Page = 0,
    int Size = 50);

/// <summary>
/// Ürün kodu ile ürün sorgusu. Kod önce model kodu, bulunamazsa stok kodu olarak aranır.
/// </summary>
public sealed record BeymenProductCodeQuery(string ProductCode);

/// <summary>
/// Barkod ile ürün sorgusu.
/// </summary>
public sealed record BeymenProductBarcodeQuery(string Barcode);

/// <summary>
/// Tarih aralığına göre ürün sorgusu. Beymen ürün API'sinde tarih filtresi olmadığından aralıktaki siparişler
/// sayfa sayfa taranır ve siparişlerde geçen modellerin ürün kartları (tüm varyantlarıyla) döner.
/// </summary>
/// <param name="StartDate">Sipariş tarihi başlangıcı (Beymen gün hassasiyetinde filtreler).</param>
/// <param name="EndDate">Sipariş tarihi bitişi.</param>
/// <param name="Page">Taramaya başlanacak 0 tabanlı sipariş sayfası; önceki yanıttaki <c>NextPage</c> verilerek devam edilir.</param>
/// <param name="MaxOrderRequests">Taramada okunacak en fazla sipariş sayfası (1-100, sayfa başına 100 sipariş).</param>
public sealed record BeymenProductDateRangeQuery(
    DateTime StartDate,
    DateTime EndDate,
    int Page = 0,
    int MaxOrderRequests = 20);
