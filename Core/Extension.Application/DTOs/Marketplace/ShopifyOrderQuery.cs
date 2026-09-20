using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Shopify sipariş select sorgu parametreleri.
/// </summary>
public sealed record ShopifyOrderQuery(
    string? OrderId = null,
    int Limit = 1);

/// <summary>
/// Shopify sipariş listeleme sorgu parametreleri. Tarih filtresi createdAt alanına uygulanır.
/// </summary>
/// <param name="StartDate">Oluşturulma başlangıç tarihi (opsiyonel).</param>
/// <param name="EndDate">Oluşturulma bitiş tarihi (opsiyonel).</param>
/// <param name="FinancialStatus">Ödeme durumu: paid, pending, authorized, refunded, partially_refunded, voided (opsiyonel).</param>
/// <param name="FulfillmentStatus">Gönderi durumu: unshipped, shipped, partial, unfulfilled, fulfilled (opsiyonel).</param>
/// <param name="Search">Ek Shopify arama söz dizimi, örn. email:ali@x.com veya tag:vip (opsiyonel).</param>
/// <param name="Limit">Sayfa başına sipariş sayısı (1-10).</param>
/// <param name="After">Sonraki sayfa için önceki yanıttaki EndCursor.</param>
public sealed record ShopifyOrderListQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    string? FinancialStatus = null,
    string? FulfillmentStatus = null,
    string? Search = null,
    int Limit = 10,
    string? After = null);

/// <summary>
/// Shopify sipariş listeleme sonucu (cursor sayfalama).
/// </summary>
public sealed record ShopifyOrderPage(
    List<ShopifyOrder> Orders,
    bool HasNextPage,
    string? EndCursor);
