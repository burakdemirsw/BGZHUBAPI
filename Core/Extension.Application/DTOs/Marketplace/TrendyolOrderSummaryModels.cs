using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Trendyol sipariş özeti sorgusu. Tarihler Türkiye saatiyle sipariş tarihidir; ikisi de zorunludur.
/// </summary>
public sealed record TrendyolOrderSummaryQuery(DateTime? StartDate = null, DateTime? EndDate = null);

/// <summary>
/// Sipariş tarihi verilen aralıkta olan Trendyol siparişlerinin adedi ve durum dağılımı.
/// </summary>
/// <param name="StartDate">Aralığın başlangıcı (Türkiye saati).</param>
/// <param name="EndDate">Aralığın bitişi (Türkiye saati, dahil).</param>
/// <param name="OrderCount">Tekil sipariş adedi (iptaller dahil).</param>
/// <param name="CancelledOrderCount">Bütün paketleri iptal edilen / tedarik edilemeyen sipariş adedi.</param>
/// <param name="PartiallyCancelledOrderCount">Yalnız bir kısmı iptal edilen sipariş adedi; <paramref name="ActiveOrderCount"/> içindedir.</param>
/// <param name="ActiveOrderCount">İptaller çıkınca kalan sipariş adedi.</param>
/// <param name="PackageCount">Bu siparişlerin paket adedi; bir sipariş birden çok pakete bölünebilir.</param>
/// <param name="PackagesByStatus">Durum adı → paket adedi, çoktan aza.</param>
/// <param name="ScannedPackageCount">Sayım için okunan paket adedi.</param>
/// <param name="IsTruncated">Okuma sınırına varıldı; sayılar eksiktir.</param>
public sealed record TrendyolOrderSummary(
    DateTime StartDate,
    DateTime EndDate,
    int OrderCount,
    int CancelledOrderCount,
    int PartiallyCancelledOrderCount,
    int ActiveOrderCount,
    int PackageCount,
    Dictionary<string, int> PackagesByStatus,
    int ScannedPackageCount,
    bool IsTruncated);
