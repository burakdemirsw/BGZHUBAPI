using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol müşteri sorgusu. Trendyol'da müşteri listeleme API'si bulunmadığından profil, verilen tarih aralığındaki
/// siparişler taranarak türetilir; customerId, email, name veya phone alanlarından en az biri zorunludur.
/// </summary>
/// <param name="StartDate">Tarama başlangıcı (varsayılan: EndDate - 14 gün).</param>
/// <param name="EndDate">Tarama bitişi (varsayılan: şimdi).</param>
/// <param name="MaxRequests">Pazaryerine atılacak en fazla sayfa isteği; aşılırsa sonuç IsTruncated=true döner.</param>
public sealed record TrendyolCustomerQuery(
    string? CustomerId = null,
    string? Email = null,
    string? Name = null,
    string? Phone = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int MaxRequests = 10);

/// <summary>
/// Boyner müşteri sorgusu; Trendyol ile aynı sözleşme (siparişlerden türetilir).
/// </summary>
public sealed record BoynerCustomerQuery(
    string? CustomerId = null,
    string? Email = null,
    string? Name = null,
    string? Phone = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int MaxRequests = 10);

/// <summary>
/// Hepsiburada müşteri sorgusu. OMS sipariş listesi 24 saatlik pencerelerle tarandığı için varsayılan aralık 3 gündür.
/// </summary>
public sealed record HepsiburadaCustomerQuery(
    string? CustomerId = null,
    string? Email = null,
    string? Name = null,
    string? Phone = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int MaxRequests = 10);

/// <summary>
/// Beymen müşteri sorgusu. Beymen siparişlerinde müşteri ID ve e-posta bulunmadığından name veya phone ile aranır.
/// </summary>
public sealed record BeymenCustomerQuery(
    string? Name = null,
    string? Phone = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int MaxRequests = 10);

/// <summary>
/// Siparişlerden türetilen müşteri arama sonucu.
/// </summary>
/// <param name="ScannedOrderCount">Filtre uygulanmadan önce okunan sipariş (Hepsiburada'da sipariş satırı) sayısı.</param>
/// <param name="RequestCount">Pazaryerine atılan istek sayısı.</param>
/// <param name="IsTruncated">MaxRequests sınırına takıldığı için aralığın tamamı taranamadıysa true.</param>
public sealed record MarketplaceCustomerResponse(
    string Provider,
    List<MarketplaceCustomerProfile> Customers,
    DateTime StartDate,
    DateTime EndDate,
    int ScannedOrderCount,
    int RequestCount,
    bool IsTruncated);

/// <summary>
/// Sipariş geçmişinden gruplanmış müşteri profili.
/// </summary>
public sealed record MarketplaceCustomerProfile(
    string? CustomerId,
    string? FullName,
    string? Email,
    string? Phone,
    int OrderCount,
    decimal TotalAmount,
    string? CurrencyCode,
    DateTime? FirstOrderDate,
    DateTime? LastOrderDate,
    List<string> OrderNumbers,
    MarketplaceCustomerAddress? LastAddress);

/// <summary>
/// Müşterinin son siparişindeki teslimat adresi.
/// </summary>
public sealed record MarketplaceCustomerAddress(
    string? FullName,
    string? Address,
    string? City,
    string? District,
    string? PostalCode,
    string? Phone);
