using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.Report;

/// <summary>Sohbetteki bir yanıt; tarif istemciden alınmaz, yanıtın kaydından okunur.</summary>
public sealed record AiReportMessageRequest(Guid ConversationId, Guid MessageId);

/// <summary>Kaydetme penceresinin ilk değerleri.</summary>
/// <param name="Period">Yanıttaki dönem; tarihler sabitse null.</param>
/// <param name="SupportsPeriod">Kaynak liste tarihle okunuyor; dönem seçilebilir.</param>
/// <param name="FixedRange">Yanıttaki sabit tarih aralığı (ör. 01.12.2026 - 05.12.2026).</param>
public sealed record AiReportDraftResponse(string Name, string? Period, bool SupportsPeriod, string? FixedRange);

public sealed record SaveAiReportRequest(
    Guid ConversationId,
    Guid MessageId,
    string Name,
    string? Description,
    string? Period,
    bool IsShared);

public sealed record UpdateAiReportRequest(string Name, string? Description, string? Period, bool IsShared);

/// <summary>Liste ve detay satırı.</summary>
/// <param name="IsOwner">Raporu yazan kullanıcı; yalnız o değiştirir, siler ve zamanlar.</param>
/// <param name="PeriodLabel">Dönemin adı; sabit tarihliyse aralık, tarihsizse null.</param>
/// <param name="Schedules">Mail zamanlamaları, sıradaki önce; yalnız raporu yazan görür.</param>
public sealed record AiReportResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsShared,
    bool IsOwner,
    string OwnerName,
    string? Period,
    string? PeriodLabel,
    bool SupportsPeriod,
    Guid? ConversationId,
    DateTime? LastRunDate,
    int? LastRowCount,
    DateTime CreatedDate,
    List<AiReportScheduleResponse> Schedules,
    string? Command = null);

/// <summary>Raporun AI Sohbet kısayolu; boş değer kısayolu kaldırır.</summary>
public sealed record SetAiReportCommandRequest(string? Command);

/// <summary>AI Sohbet'te "/" yazınca listelenen kısayol.</summary>
/// <param name="Command">Başında "/" olmadan.</param>
/// <param name="IsOwner">Kullanıcının kendi kısayolu; değilse şirketinde paylaşılan bir rapordur.</param>
public sealed record AiReportShortcutResponse(Guid ReportId, string Command, string Name, string? Description, bool IsOwner, string OwnerName);

/// <param name="IsUpdated">Kullanıcının aynı adlı kısayolu vardı; tarifi değişti.</param>
public sealed record AiReportShortcutSaveResult(Guid ReportId, bool IsUpdated);

/// <param name="Period">Kayıtlı dönemin yerine geçer; boşsa raporun kendi dönemi.</param>
/// <param name="Refresh">Az önce hesaplanan sonuç yerine kaynaklar yeniden okunur.</param>
public sealed record RunAiReportRequest(string? Period = null, bool Refresh = false);

public sealed record AiReportColumnResponse(string Title, bool IsNumeric);

/// <summary>Raporun nasıl hesaplandığını anlatan satır (ör. Süzgeç: Durum eşit değil İptal).</summary>
public sealed record AiReportDetailResponse(string Label, string Value);

/// <summary>Raporun sonucu. Ekrana en fazla ilk satırlar gelir; tamamı Excel'dedir.</summary>
/// <param name="PreparedDate">Hazırlanma zamanı (Türkiye saati).</param>
/// <param name="Totals">Genel toplam satırı (kolonlarla aynı sırada); toplanan kolon yoksa null.</param>
/// <param name="RecordCount">Kaynaklardan okunan kayıt adedi.</param>
/// <param name="IsTruncated">Okuma sınırına varıldı; sonuç eksiktir.</param>
public sealed record AiReportResultResponse(
    string? PeriodLabel,
    string? DateRange,
    List<AiReportColumnResponse> Columns,
    List<List<string?>> Rows,
    List<string?>? Totals,
    int TotalRowCount,
    int RecordCount,
    bool IsTruncated,
    DateTime PreparedDate,
    List<AiReportDetailResponse> Details);

/// <summary>Şirketin rapor gönderilebilecek kullanıcısı.</summary>
public sealed record AiReportRecipientResponse(string Name, string Email);

/// <param name="AllowExternal">Şirket kullanıcısı olmayan adreslere gönderim onaylandı.</param>
public sealed record SendAiReportRequest(
    List<string> Recipients,
    string? Note,
    string? Period,
    bool AllowExternal);

/// <param name="Status"><see cref="AiReportDeliveryStatuses"/> değeri.</param>
public sealed record AiReportDeliveryResponse(
    DateTime CreatedDate,
    string Status,
    List<string> Recipients,
    bool IsScheduled,
    string UserName,
    int? RowCount,
    string? ErrorMessage);

/// <param name="Frequency"><see cref="AiReportFrequencies"/> değeri.</param>
/// <param name="DayOfWeek">1 pazartesi … 7 pazar.</param>
/// <param name="SendTime">Türkiye saati, HH:mm.</param>
/// <param name="RunDate">Tek seferlik gönderimin günü.</param>
/// <param name="ScheduleId">Değiştirilecek zamanlama; boşsa yenisi eklenir.</param>
public sealed record SaveAiReportScheduleRequest(
    string Frequency,
    int? DayOfWeek,
    int? DayOfMonth,
    string SendTime,
    List<string> Recipients,
    string? Note,
    bool SkipIfEmpty,
    bool IsActive,
    bool AllowExternal,
    DateOnly? RunDate = null,
    Guid? ScheduleId = null);

public sealed record AiReportScheduleResponse(
    Guid Id,
    string Frequency,
    DateOnly? RunDate,
    int? DayOfWeek,
    int? DayOfMonth,
    string SendTime,
    List<string> Recipients,
    string? Note,
    bool SkipIfEmpty,
    bool IsActive,
    DateTime NextRunDate);

public static class AiReportFrequencies
{
    /// <summary>Seçilen gün bir kez; gönderilince zamanlama silinir.</summary>
    public const string Once = "once";

    public const string Daily = "daily";
    public const string Weekly = "weekly";
    public const string Monthly = "monthly";
}

public static class AiReportDeliveryStatuses
{
    public const string Sent = "sent";

    /// <summary>Alıcıların yalnız bir kısmına ulaştı.</summary>
    public const string Partial = "partial";

    public const string Failed = "failed";

    /// <summary>Dönemde kayıt olmadığı için gönderilmedi.</summary>
    public const string Skipped = "skipped";
}
