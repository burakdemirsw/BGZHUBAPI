using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Application.DTOs.Billing;
using global::Application.DTOs.CompanyReport;
using global::Application.Services;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <summary>Şirket Raporları: Akıllı Uyarılar. Dönemde yakalanan olaylar ve şirketin şu an çalışan otomasyonları.</summary>
public sealed class SmartAlertCompanyReportSource(
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository) : ICompanyReportSource
{
    private const string Events = "events";
    private const string Open = "open";
    private const string Automations = "automations";

    /// <inheritdoc />
    public string AppCode => AppCodes.SmartAlerts;

    /// <inheritdoc />
    public IReadOnlyList<CompanyReportMetric> Metrics { get; } =
    [
        new(Events, "Yakalanan olay", "Dönemde otomasyonların yakaladığı olay", CompanyReportFormats.Count, CompanyReportGoals.Neutral, s => s[Events]),
        new(Open, "Süren uyarı", "Dönemde yakalanıp hâlâ süren, kapatılmamış uyarı", CompanyReportFormats.Count, null, s => s[Open]),
        new(Automations, "Çalışan otomasyon", "Şu an açık olan otomasyon; dönemden bağımsızdır", CompanyReportFormats.Count, null, s => s[Automations]),
    ];

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CompanyReportSums>> ReadAsync(CompanyReportPeriod period, CancellationToken cancellationToken = default)
    {
        var alerts = await alertRepository
            .GetWhere(a => a.CreatedDate >= period.FromUtc && a.CreatedDate < period.ToUtc, tracking: false)
            .GroupBy(a => a.CompanyId)
            .Select(g => new { CompanyId = g.Key, Events = g.Count(), Open = g.Count(a => a.ResolvedDate == null && a.DismissedDate == null) })
            .ToDictionaryAsync(g => g.CompanyId, cancellationToken);

        var today = SmartAlertTime.Today();
        var automations = await automationRepository
            .GetWhere(a => a.IsEnabled && (a.StartDate == null || a.StartDate <= today) && (a.EndDate == null || a.EndDate >= today), tracking: false)
            .GroupBy(a => a.CompanyId)
            .Select(g => new { CompanyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Count, cancellationToken);

        return alerts.Keys.Union(automations.Keys).ToDictionary(companyId => companyId, companyId =>
        {
            var alert = alerts.GetValueOrDefault(companyId);
            return new CompanyReportSums
            {
                [Events] = alert?.Events ?? 0,
                [Open] = alert?.Open ?? 0,
                [Automations] = automations.GetValueOrDefault(companyId),
            };
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, DateTime>> ReadLastActivityAsync(CancellationToken cancellationToken = default)
        => await alertRepository
            .GetAll(tracking: false)
            .GroupBy(a => a.CompanyId)
            .Select(g => new { CompanyId = g.Key, Date = g.Max(a => a.CreatedDate) })
            .ToDictionaryAsync(g => g.CompanyId, g => g.Date, cancellationToken);
}
