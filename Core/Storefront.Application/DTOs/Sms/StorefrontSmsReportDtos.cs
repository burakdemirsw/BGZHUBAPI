using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Sms;

/// <summary>Panelde görünen gönderim sonucu.</summary>
public static class StorefrontSmsPanelStatuses
{
    public const string Sent = "sent";
    public const string Failed = "failed";
}

/// <summary>
/// Panel: asistanın gönderdiği SMS'lerin özeti. Tarihler Türkiye günüdür, ikisi de dahildir; boşsa son 30 gün, en fazla 366 gün.
/// </summary>
public sealed record StorefrontSmsReportRequest(
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Dönemin toplamı. PersonCount SMS ulaşan farklı numara sayısıdır.</summary>
public sealed record StorefrontSmsReportTotals(int Total, int Sent, int Failed, int PersonCount);

/// <summary>Bir günün (Türkiye) sayıları; SMS gitmeyen günler de sıfırla döner.</summary>
public sealed record StorefrontSmsReportDay(DateTime Date, int Sent, int Failed);

/// <summary>SMS türüne göre sayılar. Type: StorefrontCodes.SmsTypes.</summary>
public sealed record StorefrontSmsReportTypeRow(string Type, int Total, int Sent, int Failed);

/// <summary>Gönderilemeyen SMS'lerin nedeni; Reason boşsa neden bilinmiyor.</summary>
public sealed record StorefrontSmsReportReasonRow(string? Reason, int Count);

/// <summary>SMS sağlayıcısına göre sayılar; ProviderCode boşsa sağlayıcı bulunamadı ya da kaydedilmedi.</summary>
public sealed record StorefrontSmsReportProviderRow(string? ProviderCode, int Total, int Sent, int Failed);

/// <summary>StartDate ve EndDate uygulanan dönemdir. FailureReasons en sık 10 nedendir.</summary>
public sealed record StorefrontSmsReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    StorefrontSmsReportTotals Totals,
    IReadOnlyList<StorefrontSmsReportDay> Days,
    IReadOnlyList<StorefrontSmsReportTypeRow> ByType,
    IReadOnlyList<StorefrontSmsReportReasonRow> FailureReasons,
    IReadOnlyList<StorefrontSmsReportProviderRow> ByProvider);

/// <summary>
/// Panel: SMS'ler tek tek, yeniden eskiye. Search: telefon, müşteri adı, SMS metni. Type: StorefrontCodes.SmsTypes; Status:
/// <see cref="StorefrontSmsPanelStatuses"/>; boş hepsi. Dönem özet isteğindeki gibidir.
/// </summary>
public sealed record StorefrontSmsListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Type = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>Message boşsa SMS, metinler kaydedilmeye başlamadan önce gitmiştir. Doğrulama kodu metinde kapalı döner.</summary>
public sealed record StorefrontSmsListItemResponse(
    Guid Id,
    Guid SessionId,
    string Type,
    string? CustomerName,
    string CustomerPhone,
    string? Message,
    string? ProviderCode,
    string Status,
    string? ErrorMessage,
    DateTime CreatedDate);

public sealed record StorefrontSmsListResponse(IReadOnlyList<StorefrontSmsListItemResponse> Items, int TotalCount);
