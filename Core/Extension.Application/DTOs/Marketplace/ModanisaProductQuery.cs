using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa ürün sorgulama parametreleri (GET /products/filter). Filtre verilmezse gönderilen ürünler sayfalı döner.
/// </summary>
/// <param name="ProductId">Tedarikçinin ürün kodu.</param>
/// <param name="Barcode">Varyant barkodu.</param>
/// <param name="RequestId">Ürün gönderiminde Modanisa'nın döndüğü takip kodu.</param>
/// <param name="StartDate">Gönderim tarihi başlangıcı.</param>
/// <param name="EndDate">Gönderim tarihi bitişi.</param>
/// <param name="Approve">Onay durumu filtresi.</param>
/// <param name="ProductType">api (varsayılan, yalnızca API ile gönderilenler) veya all.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu.</param>
public sealed record ModanisaProductQuery(
    string? ProductId = null,
    string? Barcode = null,
    long? RequestId = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    bool? Approve = null,
    string? ProductType = null,
    int Page = 1,
    int Size = 50);
