using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Hepsiburada sipariş select sorgu parametreleri.
/// </summary>
public sealed record HepsiburadaOrderQuery(
    string? OrderNumber = null,
    string? PackageNumber = null);

/// <summary>
/// Hepsiburada OMS sipariş listeleme sorgu parametreleri. Tarih aralığı en fazla 24 saattir;
/// daha geniş aralıkta Hepsiburada endDate'i yok sayıp startDate + 24 saat uygular.
/// </summary>
/// <param name="StartDate">Sipariş tarihi başlangıcı (opsiyonel).</param>
/// <param name="EndDate">Sipariş tarihi bitişi (opsiyonel).</param>
/// <param name="Offset">Atlanacak kayıt sayısı (0 ile başlar).</param>
/// <param name="Limit">Sayfa boyutu (1-100).</param>
public sealed record HepsiburadaOrderListQuery(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    int Offset = 0,
    int Limit = 100);
