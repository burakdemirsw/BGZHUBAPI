using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Çalıştırılmış rapor.</summary>
/// <param name="Period">Uygulanan dönem; sabit tarihli ya da tarihsiz raporda null.</param>
/// <param name="StatusCounts">Kaynak satırların durumlara dağılımı; "Durum" kolonu yoksa boş.</param>
/// <param name="SourceTitles">Okunan listelerin adları.</param>
/// <param name="IsTruncated">Okuma sınırına varıldı; sonuç eksiktir.</param>
/// <param name="PreparedAt">Hazırlanma zamanı (Türkiye saati).</param>
internal sealed record AiReportRun(
    ReportTable Table,
    string? Period,
    AiReportDateRange? Range,
    IReadOnlyDictionary<string, int> StatusCounts,
    IReadOnlyList<string> SourceTitles,
    bool IsTruncated,
    DateTime PreparedAt)
{
    /// <summary>"Geçen hafta (30.11.2026 - 06.12.2026)"; tarihsiz raporda null.</summary>
    internal string? PeriodText => Range is null ? null : AiReportPeriods.LabelOf(Period) is { } label ? $"{label} ({Range})" : Range.ToString();
}

/// <param name="Period">Tarifteki dönemin yerine geçer.</param>
/// <param name="IsStrict">Tarif yeni yazıldı: bilinmeyen kolon hatadır.</param>
/// <param name="Refresh">Az önce okunmuş liste kullanılmaz, kaynaklar yeniden okunur.</param>
internal sealed record AiReportRunOptions(string? Period = null, bool IsStrict = false, bool Refresh = false);

/// <summary>Rapor tarifini çalıştırır: kaynakları şirketin izinleriyle okur, tabloyu hesaplar.</summary>
internal interface IAiReportRunner
{
    /// <summary>Kaynaklardan en az biri tarihle okunuyor; rapora dönem seçilebilir.</summary>
    Task<bool> SupportsPeriodAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>Kaynakların sabit tarih aralığı; yazılı değilse null.</summary>
    Task<AiReportDateRange?> GetFixedRangeAsync(Guid companyId, AiReportDefinition definition, CancellationToken cancellationToken = default);

    /// <exception cref="ReportDefinitionException">Tarif sonuca uygulanamıyor.</exception>
    Task<AiReportRun> RunAsync(Guid companyId, AiReportDefinition definition, AiReportRunOptions options, CancellationToken cancellationToken = default);
}
