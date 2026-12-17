#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.CompanyReport;

// ══════════════════════════════════════════════════════════════
// Şirket Raporları: uygulamaların bütün şirketlerdeki kullanımı (yalnız Sistem Yöneticisi)
// ══════════════════════════════════════════════════════════════

/// <summary>Tarihler Türkiye günüdür, ikisi de dahildir; boşsa son 30 gün, en fazla 366 gün.</summary>
public sealed record CompanyReportRequest(DateOnly? StartDate = null, DateOnly? EndDate = null);

/// <summary>
/// Dönem ve aynı uzunluktaki hemen önceki dönem. Şirketler bütün uygulamalar için ortaktır; uygulamaların satırları
/// şirkete <see cref="CompanyReportCompany.Id"/> ile bağlanır.
/// </summary>
public sealed record CompanyReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly PreviousStartDate,
    DateOnly PreviousEndDate,
    IReadOnlyList<CompanyReportCompany> Companies,
    IReadOnlyList<CompanyReportAppResponse> Apps);

/// <param name="CreatedDate">Şirketin kayıt tarihi; aynı adlı şirketleri ayırt etmek için gösterilir.</param>
/// <param name="Licences">Geçerli lisansları; yoksa boş.</param>
public sealed record CompanyReportCompany(
    Guid Id,
    string Name,
    DateTime CreatedDate,
    bool IsBlocked,
    IReadOnlyList<CompanyReportLicence> Licences);

/// <summary>Şirketin geçerli lisansı ve açtığı uygulamalar.</summary>
public sealed record CompanyReportLicence(string Name, IReadOnlyList<string> AppCodes, DateTime EndDate, bool IsTrial);

/// <summary>Bir uygulamanın şirket şirket sayıları.</summary>
/// <param name="IsFailed">Uygulamanın sayıları okunamadı; satırlar boştur, öteki uygulamalar etkilenmez.</param>
/// <param name="Totals">Bütün şirketlerin toplamı; oran ve ortalamalar şirketlerin ortalaması değil, bütün kayıtlardan hesaplanır.</param>
/// <param name="Rows">Dönemde, önceki dönemde hareketi ya da uygulamayı açan lisansı olan şirketler.</param>
public sealed record CompanyReportAppResponse(
    string AppCode,
    string AppName,
    bool IsFailed,
    IReadOnlyList<CompanyReportMetricInfo> Metrics,
    IReadOnlyDictionary<string, decimal?> Totals,
    IReadOnlyDictionary<string, decimal?> PreviousTotals,
    IReadOnlyList<CompanyReportRow> Rows);

/// <summary>Sayının ekrandaki adı, biçimi ve değişiminin nasıl okunacağı.</summary>
/// <param name="Format"><see cref="CompanyReportFormats"/></param>
/// <param name="Goal"><see cref="CompanyReportGoals"/>; null ise önceki dönemle karşılaştırılmaz (o anki durum).</param>
public sealed record CompanyReportMetricInfo(string Key, string Label, string Description, string Format, string? Goal);

/// <param name="LastActivityDate">Şirketin uygulamadaki son hareketi (UTC), dönemden bağımsız; hiç yoksa null.</param>
/// <param name="HasLicence">Geçerli lisanslarından biri bu uygulamayı açıyor.</param>
public sealed record CompanyReportRow(
    Guid CompanyId,
    DateTime? LastActivityDate,
    bool HasLicence,
    IReadOnlyDictionary<string, decimal?> Values,
    IReadOnlyDictionary<string, decimal?> PreviousValues);

/// <summary>Ayrıntılı raporlardaki şirket seçimi.</summary>
public sealed record CompanyReportCompanyOption(Guid Id, string Name, DateTime CreatedDate);

/// <summary>Sayının ekranda yazılışı.</summary>
public static class CompanyReportFormats
{
    public const string Count = "count";
    public const string Percent = "percent";
    public const string Seconds = "seconds";
    public const string Minutes = "minutes";
    public const string Hours = "hours";
    /// <summary>TL tutar.</summary>
    public const string Money = "money";
}

/// <summary>Değişimin iyi yönü: ekranda renk buna göre seçilir.</summary>
public static class CompanyReportGoals
{
    public const string Up = "up";
    public const string Down = "down";
    /// <summary>Hacim: artması da azalması da iyi ya da kötü sayılmaz.</summary>
    public const string Neutral = "none";
}
