using System;
using System.Collections.Generic;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade raporunun aralığı (Türkiye günü, ikisi de dahil). Boşsa son 30 gün; aralık en fazla 366 gündür. Talepler
/// oluşturuldukları güne göre sayılır.
/// </summary>
public sealed record WmsReturnClaimReportRequest(
    Guid CompanyId,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Aralıkta açılan taleplerin sayıları.</summary>
/// <param name="ClaimCount">Bütün talepler (iptal edilenler dahil).</param>
/// <param name="OpenCount">Henüz karar verilmemiş talepler.</param>
/// <param name="ItemQuantity">İade edilmek istenen ürün adedi; iptal edilen talepler sayılmaz.</param>
/// <param name="OrderCount">En az bir (iptal edilmemiş) iade talebi olan sipariş.</param>
/// <param name="AverageDecisionHours">Talebin açılmasından onay / ret kararına kadar geçen ortalama süre (saat); karar yoksa null.</param>
public sealed record WmsReturnClaimReportTotals(
    int ClaimCount,
    int OpenCount,
    int AcceptedCount,
    int RejectedCount,
    int CancelledCount,
    int ItemQuantity,
    int OrderCount,
    double? AverageDecisionHours);

/// <summary>Bir günün (Türkiye saati) talepleri; talebi olmayan günler de sıfırla döner. İptaller sayılmaz.</summary>
public sealed record WmsReturnClaimReportDay(
    DateTime Date,
    int ClaimCount,
    int ItemQuantity);

/// <summary>Bir iade nedeninin, bedenin ya da iade sonrası işlemin payı.</summary>
/// <param name="Name">Ekranda gösterilecek ad; tanımı silinmişse kodun kendisi.</param>
public sealed record WmsReturnClaimReportRow(
    string Name,
    int Count);

/// <summary>En çok iade edilen ürünlerden biri.</summary>
/// <param name="ItemCode">Ürün kodu; sitede kodu yoksa boş.</param>
/// <param name="Name">Ürün adı; ad bilinmiyorsa (eski talepler) ürün kodu.</param>
/// <param name="Sizes">İade edilen bedenler ve adetleri, çoktan aza.</param>
/// <param name="TopReason">Bu üründe en çok seçilen iade nedeni.</param>
public sealed record WmsReturnClaimReportProduct(
    string? ItemCode,
    string Name,
    string? ImageUrl,
    int ItemQuantity,
    int ClaimCount,
    List<WmsReturnClaimReportRow> Sizes,
    string? TopReason);

/// <summary>İade raporu. Bütün dağılımlarda iptal edilen talepler sayılmaz; adetler ürün adedidir (işlemlerde talep).</summary>
public sealed record WmsReturnClaimReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    WmsReturnClaimReportTotals Totals,
    List<WmsReturnClaimReportDay> Days,
    List<WmsReturnClaimReportRow> Reasons,
    List<WmsReturnClaimReportRow> Sizes,
    List<WmsReturnClaimReportProduct> Products,
    List<WmsReturnClaimReportRow> AfterReturnActions);

/// <summary>Bir e-ticaret sitesinin iade oranı.</summary>
/// <param name="OrderCount">Aralıkta sitede verilen geçerli sipariş; okunamadıysa null.</param>
/// <param name="ReturnOrderCount">Aralıkta iade talebi açılan sipariş (iptaller hariç).</param>
/// <param name="Error">Sipariş sayısının neden okunamadığı.</param>
public sealed record WmsReturnClaimRateRow(
    string SiteName,
    int? OrderCount,
    int ReturnOrderCount,
    string? Error);

/// <summary>
/// İade oranı: aralıkta iade talebi açılan siparişlerin, aynı aralıkta verilen siparişlere oranı. Sipariş sayısı siteden
/// okunduğu için rapordan ayrı istenir; okunamayan site toplam orana girmez.
/// </summary>
/// <param name="RatePercent">Yüzde (2 hane); hiçbir sitenin sipariş sayısı okunamadıysa ya da sipariş yoksa null.</param>
public sealed record WmsReturnClaimRateResponse(
    double? RatePercent,
    int OrderCount,
    int ReturnOrderCount,
    List<WmsReturnClaimRateRow> Sites);
