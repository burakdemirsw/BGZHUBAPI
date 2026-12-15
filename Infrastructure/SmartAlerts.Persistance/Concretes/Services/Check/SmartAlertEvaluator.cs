using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.PushNotification;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Context.Configurations;

namespace SmartAlerts.Persistance.Concretes.Services.Check;

/// <summary>
/// Şirketin uyarı durumlarını değerlendirir: yeni durum için uyarı açar ve bildirir, süren uyarının metnini yeniler, düzeleni
/// kapatır. Kullanıcının kapattığı uyarı, durum düzelene kadar yeniden bildirilmez.
/// </summary>
public sealed class SmartAlertEvaluator(
    IEnumerable<ISmartAlertRule> rules,
    SmartAlertRuleSettingsReader ruleSettingsReader,
    ISmartAlertRepository<SmartAlert> alertRepository,
    IPushNotificationPublisher pushPublisher,
    ILogger<SmartAlertEvaluator> logger)
{
    private readonly Dictionary<string, ISmartAlertRule> _rules = rules.ToDictionary(r => r.Code);

    /// <param name="sources">Şirketin izlediği kanallar; listede olmayan kanalın uyarıları kapanır.</param>
    public async Task EvaluateAsync(Guid companyId, IReadOnlyList<SmartAlertSourceState> sources, CancellationToken cancellationToken)
    {
        foreach (var state in await ruleSettingsReader.GetAsync(companyId, cancellationToken))
        {
            var findings = await EvaluateRuleAsync(companyId, sources, state, cancellationToken);
            if (findings.Count > 0)
                await PublishAsync(companyId, state.Definition, findings, cancellationToken);
        }
    }

    /// <summary>Uyarıları kaydeder; bildirilecek durumları döner.</summary>
    private async Task<List<SmartAlertFinding>> EvaluateRuleAsync(
        Guid companyId, IReadOnlyList<SmartAlertSourceState> sources, SmartAlertRuleState state, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var code = state.Definition.Code;
        var open = await alertRepository
            .GetWhere(a => a.CompanyId == companyId && a.RuleCode == code && a.ResolvedDate == null)
            .ToDictionaryAsync(a => a.SubjectKey, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var result = state.IsEnabled
            ? await FindAsync(new SmartAlertRuleContext(companyId, sources, state.Values, state.Products, now), code, cancellationToken)
            : new SmartAlertRuleResult([], (_, _) => true);

        var findings = result.Findings.DistinctBy(f => SubjectKey(f), StringComparer.OrdinalIgnoreCase).ToList();
        var notifiedDates = await GetRecentNotificationsAsync(
            companyId, state.Definition, findings.Select(SubjectKey).Where(key => !open.ContainsKey(key)).ToList(), now, cancellationToken);

        var toNotify = new List<SmartAlertFinding>();
        foreach (var finding in findings)
        {
            if (open.Remove(SubjectKey(finding), out var alert))
            {
                Update(alert, finding, now);
                if (!ShouldNotifyAgain(alert, finding, now))
                    continue;
                alert.NotifiedDate = now;
            }
            else
            {
                // Aynı konu kısa süre önce bildirildiyse uyarı sessiz açılır.
                DateTime? previous = notifiedDates.TryGetValue(SubjectKey(finding), out var date) ? date : null;
                await alertRepository.AddAsync(Create(companyId, code, finding, previous ?? now, now));
                if (previous is not null)
                    continue;
            }

            toNotify.Add(finding);
        }

        var sourceIds = sources.Select(s => s.CompanyExtensionId).ToHashSet();
        foreach (var alert in open.Values)
        {
            var isSourceGone = alert.CompanyExtensionId is { } sourceId && !sourceIds.Contains(sourceId);
            if (isSourceGone || result.CanResolve(alert.SubjectKey, alert.CompanyExtensionId))
            {
                alert.ResolvedDate = now;
                alert.UpdatedDate = now;
            }
        }

        // Önce kayıt, sonra bildirim: kayıt yazılamazsa aynı durum sonraki turda yeniden bildirilmesin diye bildirim de gitmez.
        await alertRepository.SaveChangesAsync();
        return toNotify;
    }

    private async Task<SmartAlertRuleResult> FindAsync(SmartAlertRuleContext context, string code, CancellationToken cancellationToken)
    {
        try
        {
            return await _rules[code].EvaluateAsync(context, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Bir uyarının hatası diğerlerini durdurmaz; açık uyarılarına dokunulmaz.
            logger.LogError(ex, "Akıllı Uyarılar: uyarı değerlendirilemedi. CompanyId={CompanyId}, Rule={Rule}", context.CompanyId, code);
            return SmartAlertRuleResult.Undecided;
        }
    }

    private async Task<Dictionary<string, DateTime>> GetRecentNotificationsAsync(
        Guid companyId, SmartAlertRuleDefinition rule, List<string> subjectKeys, DateTime now, CancellationToken cancellationToken)
    {
        if (subjectKeys.Count == 0)
            return [];

        var since = now - rule.RepeatSilence;
        var rows = await alertRepository
            .GetWhere(a => a.CompanyId == companyId && a.RuleCode == rule.Code && a.NotifiedDate >= since && subjectKeys.Contains(a.SubjectKey), tracking: false)
            .GroupBy(a => a.SubjectKey)
            .Select(g => new { SubjectKey = g.Key, NotifiedDate = g.Max(a => a.NotifiedDate) })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.SubjectKey, r => r.NotifiedDate!.Value, StringComparer.OrdinalIgnoreCase);
    }

    private async Task PublishAsync(
        Guid companyId, SmartAlertRuleDefinition rule, IReadOnlyList<SmartAlertFinding> findings, CancellationToken cancellationToken)
    {
        try
        {
            var text = _rules[rule.Code].Describe(findings);
            await pushPublisher.PublishAsync(new PushNotificationMessage(
                companyId,
                SmartAlertPushTypes.CodeOf(rule.Code),
                text.Title,
                text.Body,
                $"{SmartAlertPushTypes.MenuUrl}?rule={rule.Code}",
                $"smart-alert-{rule.Code}"), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Uyarı listede durur; yalnız telefona gitmemiştir.
            logger.LogWarning(ex, "Akıllı Uyarılar: bildirim gönderilemedi. CompanyId={CompanyId}, Rule={Rule}", companyId, rule.Code);
        }
    }

    private static bool ShouldNotifyAgain(SmartAlert alert, SmartAlertFinding finding, DateTime now)
        => finding.Renotify is { } renotify
           && alert is { DismissedDate: null, NotifiedDate: { } notifiedDate }
           && renotify.LatestChangeDate > notifiedDate
           && now - notifiedDate >= renotify.MinInterval;

    private static SmartAlert Create(Guid companyId, string ruleCode, SmartAlertFinding finding, DateTime notifiedDate, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId,
        RuleCode = ruleCode,
        SubjectKey = SubjectKey(finding),
        CompanyExtensionId = finding.CompanyExtensionId,
        Title = SmartAlertText.Shorten(finding.Title, SmartAlertColumnLengths.ProductName),
        Detail = SmartAlertText.Shorten(finding.Detail, SmartAlertColumnLengths.Detail),
        LinkUrl = finding.LinkUrl,
        NotifiedDate = notifiedDate,
        CreatedDate = now,
        UpdatedDate = now
    };

    private static void Update(SmartAlert alert, SmartAlertFinding finding, DateTime now)
    {
        var title = SmartAlertText.Shorten(finding.Title, SmartAlertColumnLengths.ProductName);
        var detail = SmartAlertText.Shorten(finding.Detail, SmartAlertColumnLengths.Detail);
        if (alert.Title == title && alert.Detail == detail && alert.LinkUrl == finding.LinkUrl)
            return;

        alert.Title = title;
        alert.Detail = detail;
        alert.LinkUrl = finding.LinkUrl;
        alert.UpdatedDate = now;
    }

    private static string SubjectKey(SmartAlertFinding finding)
        => finding.SubjectKey.Length <= SmartAlertColumnLengths.SubjectKey ? finding.SubjectKey : finding.SubjectKey[..SmartAlertColumnLengths.SubjectKey];
}
