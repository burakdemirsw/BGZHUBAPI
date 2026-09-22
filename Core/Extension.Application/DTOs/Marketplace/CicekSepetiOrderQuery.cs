using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti sipariş listeleme parametreleri (POST /Order/GetOrders). Her alt sipariş (orderItem) ayrı satır döner.
/// </summary>
/// <param name="StartDate">Bu tarihten sonraki siparişler; OrderNo / OrderItemNo yoksa zorunlu.</param>
/// <param name="EndDate">Bu tarihten önceki siparişler; aralık en fazla 14 gün.</param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="PageSize">Sayfa boyutu; en fazla 100.</param>
/// <param name="StatusId">1 Yeni, 2 Hazırlanıyor, 11 Kargoya Verilecek, 5 Kargoya Verildi, 7 Teslim Edildi.</param>
/// <param name="OrderNo">Ana sipariş numarası; OrderItemNo ile birlikte verilirse bu dikkate alınır.</param>
/// <param name="OrderItemNo">Alt sipariş numarası.</param>
/// <param name="IsOrderStatusActive">Aktif siparişler için true, pasifler için false.</param>
public sealed record CicekSepetiOrderQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 0,
    int PageSize = 100,
    int? StatusId = null,
    long? OrderNo = null,
    long? OrderItemNo = null,
    bool? IsOrderStatusActive = null);

/// <summary>
/// Çiçeksepeti fatura gönderim isteği (POST /Branch/SendInvoiceMail). Fatura kuyruğa alınır ve müşteriye mail atılır.
/// </summary>
/// <param name="Items">Fatura gönderilecek alt siparişler.</param>
public sealed record CicekSepetiSendInvoiceRequest(IReadOnlyList<CicekSepetiInvoiceItem>? Items = null);

/// <summary>
/// Tek alt sipariş için fatura. Document (base64 PDF) veya DocumentUrl (PDF linki) alanlarından biri zorunludur.
/// </summary>
/// <param name="OrderItemId">Alt sipariş numarası (GetOrders çıktısındaki orderItemId).</param>
/// <param name="Document">Base64 kodlanmış PDF fatura.</param>
/// <param name="DocumentUrl">PDF uzantılı fatura linki.</param>
public sealed record CicekSepetiInvoiceItem(
    long? OrderItemId = null,
    string? Document = null,
    string? DocumentUrl = null);
