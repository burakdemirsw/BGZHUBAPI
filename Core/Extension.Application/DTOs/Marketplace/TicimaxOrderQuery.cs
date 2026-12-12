using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax sipariş select sorgu parametreleri.
/// </summary>
public sealed record TicimaxOrderQuery(
    int? OrderId = null,
    string? OrderNumber = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Page = 1,
    int PageSize = 25);

/// <summary>
/// Durumu verilen aralıkta değişen Ticimax siparişleri (WebSiparisFiltre.DurumTarihiBas / DurumTarihiSon).
/// Tarihler Türkiye saatidir (Ticimax'in tuttuğu saat). Ürün / ödeme detayı getirilmez.
/// </summary>
public sealed record TicimaxOrderStatusDateQuery(
    DateTime StartDate,
    DateTime EndDate,
    int Page = 1,
    int PageSize = 100);

/// <summary>
/// Ticimax tekil sipariş sorgusu (sipariş ID bazlı).
/// </summary>
public sealed record TicimaxOrderIdQuery(int OrderId = 0);

/// <summary>
/// Ticimax tekil sipariş sorgusu (sipariş numarası bazlı).
/// </summary>
public sealed record TicimaxOrderNumberQuery(string? OrderNumber = null);
