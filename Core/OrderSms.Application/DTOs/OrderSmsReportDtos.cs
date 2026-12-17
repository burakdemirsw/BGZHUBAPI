using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>
/// Gönderim raporu aralığı (Türkiye günü, ikisi de dahil). Boşsa son 30 gün; aralık en fazla 366 gündür.
/// Kayıtlar açıldıkları güne göre sayılır.
/// </summary>
/// <param name="CompanyId">Boşsa kullanıcının şirketi; başka şirketi yalnız Sistem Yöneticisi isteyebilir.</param>
public sealed record OrderSmsReportRequest(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    Guid? CompanyId = null);

/// <summary>Aralıktaki kayıtların duruma göre sayıları.</summary>
/// <param name="Pending">Gönderiliyor, takip numarası ya da sessiz saatin bitmesini bekleyen kayıtlar.</param>
public sealed record OrderSmsReportTotals(
    int Total,
    int Sent,
    int Failed,
    int Pending);

/// <summary>Bir günün (Türkiye saati) sayıları; kaydı olmayan günler de sıfırla döner.</summary>
public sealed record OrderSmsReportDay(
    DateTime Date,
    int Sent,
    int Failed,
    int Pending);

/// <summary>Sipariş durumuna göre sayılar.</summary>
public sealed record OrderSmsReportStatusRow(
    string OrderStatusCode,
    string OrderStatusName,
    int Total,
    int Sent,
    int Failed,
    int Pending);

/// <summary>Başarısız gönderimlerin nedeni ve sayısı.</summary>
public sealed record OrderSmsReportReasonRow(
    string Reason,
    int Count);

/// <summary>SMS terminaline göre sayılar.</summary>
/// <param name="SmsProviderCode">telsam, netgsm; terminal seçilmeden açılan kayıtta boş.</param>
public sealed record OrderSmsReportProviderRow(
    string? SmsProviderCode,
    int Total,
    int Sent,
    int Failed);

/// <summary>E-Ticaret SMS gönderim raporu.</summary>
/// <param name="FailureReasons">En sık 10 başarısızlık nedeni.</param>
public sealed record OrderSmsReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    OrderSmsReportTotals Totals,
    List<OrderSmsReportDay> Days,
    List<OrderSmsReportStatusRow> ByOrderStatus,
    List<OrderSmsReportReasonRow> FailureReasons,
    List<OrderSmsReportProviderRow> BySmsProvider);
