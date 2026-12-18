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
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Triggers;
using SmartAlerts.Persistance.Context.Configurations;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>
/// Değişen ürün ve siparişleri şirketin açık otomasyonlarına verir (stok olayları ürünün her varyasyonuna ayrı, fiyat olayları ürüne
/// bakar): olay gerçekleştiyse uyarı açar ve bildirir (telefon, açıksa mail ve SMS), süren
/// uyarının metnini yeniler, düzeleni kapatır. Kullanıcının kapattığı uyarı, durum düzelene kadar yeniden bildirilmez. Bir
/// otomasyonun aynı anda bulduğu uyarılar tek bildirimde gider. Başlangıç tarihi gelmemiş otomasyon atlanır.
/// </summary>
public sealed class SmartAlertEvaluator(
    ISmartAlertRepository<SmartAlert> alertRepository,
    IPushNotificationPublisher pushPublisher,
    ILogger<SmartAlertEvaluator> logger)
{
    /// <summary>Tek sorguda aranan en fazla konu.</summary>
    private const int KeyBatch = 500;

    internal Task EvaluateProductsAsync(
        Guid companyId, IReadOnlyList<SmartAlertAutomationState> automations, IReadOnlyList<SmartAlertProductChange> changes, CancellationToken cancellationToken)
    {
        var pending = new List<Pending>();
        foreach (var automation in automations)
        {
            if (!automation.HasStarted)
                continue;

            foreach (var change in changes)
            {
                // İzlenmeyen ürünün / varyasyonun (seçimden çıkarılan) açık uyarısı kapanır.
                if (automation.Trigger is ISmartAlertProductTrigger productTrigger)
                {
                    Add(automation, change.SubjectKey,
                        automation.Products.CoversProduct(change.After.Id) ? productTrigger.Evaluate(change, automation) : SmartAlertDecision.Resolve);
                }
                else if (automation.Trigger is ISmartAlertStockTrigger stockTrigger)
                {
                    foreach (var stock in change.Stock)
                    {
                        var isCovered = stock.VariantId is { } variantId
                            ? automation.Products.CoversVariant(stock.ProductId, variantId)
                            : automation.Products.CoversProduct(stock.ProductId);
                        Add(automation, stock.SubjectKey, isCovered ? stockTrigger.Evaluate(stock, automation) : SmartAlertDecision.Resolve);
                    }

                    // Varyasyonları okununca ürünün kendisine açılmış eski stok uyarısı kapanır; uyarı varyasyona açılır.
                    if (change.HasVariants)
                        Add(automation, change.SubjectKey, SmartAlertDecision.Resolve);
                }
            }
        }

        return ApplyAsync(companyId, pending, cancellationToken);

        void Add(SmartAlertAutomationState automation, string subjectKey, SmartAlertDecision decision)
        {
            if (decision.Kind != SmartAlertDecisionKind.None)
                pending.Add(new Pending(automation, subjectKey, decision));
        }
    }

    internal Task EvaluateOrderAsync(
        Guid companyId, IReadOnlyList<SmartAlertAutomationState> automations, SmartAlertOrderChange change, CancellationToken cancellationToken)
    {
        var pending = new List<Pending>();
        foreach (var automation in automations)
        {
            if (!automation.HasStarted || automation.Trigger is not ISmartAlertOrderTrigger trigger)
                continue;

            var isCovered = automation.Definition.ProductSelection is null || automation.Products.CoversAny(change.Items);
            var decision = isCovered ? trigger.Evaluate(change, automation) : SmartAlertDecision.Resolve;
            if (decision.Kind != SmartAlertDecisionKind.None)
                pending.Add(new Pending(automation, change.SubjectKey, decision));
        }

        return ApplyAsync(companyId, pending, cancellationToken);
    }

    /// <summary>Verilen konuların (ör. siteden kalkan ürünler) bütün otomasyonlardaki açık uyarılarını kapatır.</summary>
    internal async Task ResolveSubjectsAsync(Guid companyId, IReadOnlyCollection<string> subjectKeys, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        foreach (var keys in subjectKeys.Chunk(KeyBatch))
        {
            await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate == null && keys.Contains(a.SubjectKey))
                .ExecuteUpdateAsync(u => u
                    .SetProperty(a => a.ResolvedDate, (DateTime?)now)
                    .SetProperty(a => a.UpdatedDate, now), cancellationToken);
        }
    }

    private async Task ApplyAsync(Guid companyId, List<Pending> pending, CancellationToken cancellationToken)
    {
        if (pending.Count == 0)
            return;

        // Aynı otomasyon + konu iki kez geldiyse sonuncusu geçer.
        pending = pending.GroupBy(p => p.Key).Select(g => g.Last()).ToList();
        var now = DateTime.UtcNow;
        var open = await GetOpenAsync(companyId, pending, cancellationToken);
        var toNotify = new List<(SmartAlertAutomationState Automation, SmartAlertFinding Finding)>();
        var toCreate = new List<Pending>();

        // Önce süren uyarılar güncellenir / kapanır, sonra yeniler açılır: aynı konunun eski uyarısı kapanmadan yenisi yazılamaz
        // (otomasyon + konu başına tek açık uyarı).
        foreach (var item in pending)
        {
            open.TryGetValue(item.Key, out var alert);
            if (item.Decision.Kind == SmartAlertDecisionKind.Resolve)
            {
                if (alert is not null)
                    Close(alert, now);
                continue;
            }

            var finding = item.Decision.Finding!;
            if (alert is null)
            {
                toCreate.Add(item);
            }
            else if (finding.IsNewEvent)
            {
                // Yeni olay (ör. yeniden stok eklendi) ayrı satırdır; öncekinin geçmişi korunur.
                Close(alert, now);
                toCreate.Add(item);
            }
            else
            {
                Update(alert, finding, now);
            }
        }

        await alertRepository.SaveChangesAsync();

        var recent = await GetRecentNotificationsAsync(toCreate, now, cancellationToken);
        foreach (var item in toCreate)
        {
            var finding = item.Decision.Finding!;
            // Aynı konu kısa süre önce bildirildiyse uyarı sessiz açılır ve önceki bildirimin anını taşır.
            DateTime? previous = !finding.IsNewEvent && recent.TryGetValue(item.Key, out var notified) ? notified : null;
            await alertRepository.AddAsync(Create(companyId, item.Automation, item.SubjectKey, finding, previous ?? now, now));
            if (previous is null)
                toNotify.Add((item.Automation, finding));
        }

        // Önce kayıt, sonra bildirim: kayıt yazılamazsa bildirim de gitmez.
        await alertRepository.SaveChangesAsync();

        foreach (var group in toNotify.GroupBy(n => n.Automation))
            await PublishAsync(companyId, group.Key, group.Select(n => n.Finding).ToList(), cancellationToken);
    }

    private async Task<Dictionary<(Guid, string), SmartAlert>> GetOpenAsync(Guid companyId, List<Pending> pending, CancellationToken cancellationToken)
    {
        var automationIds = pending.Select(p => p.Automation.Automation.Id).Distinct().ToList();
        var open = new Dictionary<(Guid, string), SmartAlert>();
        foreach (var keys in pending.Select(p => p.SubjectKey).Distinct(StringComparer.OrdinalIgnoreCase).Chunk(KeyBatch))
        {
            var rows = await alertRepository
                .GetWhere(a => a.CompanyId == companyId && a.ResolvedDate == null && a.AutomationId != null
                               && automationIds.Contains(a.AutomationId.Value) && keys.Contains(a.SubjectKey))
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
                open[(row.AutomationId!.Value, row.SubjectKey)] = row;
        }

        return open;
    }

    /// <summary>Konuların, olayın sessiz kalma süresi içindeki son bildirimi.</summary>
    private async Task<Dictionary<(Guid, string), DateTime>> GetRecentNotificationsAsync(List<Pending> toCreate, DateTime now, CancellationToken cancellationToken)
    {
        var result = new Dictionary<(Guid, string), DateTime>();
        foreach (var group in toCreate.Where(p => p.Automation.Definition.RepeatSilence > TimeSpan.Zero).GroupBy(p => p.Automation))
        {
            var automationId = group.Key.Automation.Id;
            var since = now - group.Key.Definition.RepeatSilence;
            foreach (var keys in group.Select(p => p.SubjectKey).Chunk(KeyBatch))
            {
                var rows = await alertRepository
                    .GetWhere(a => a.AutomationId == automationId && a.NotifiedDate >= since && keys.Contains(a.SubjectKey), tracking: false)
                    .GroupBy(a => a.SubjectKey)
                    .Select(g => new { SubjectKey = g.Key, NotifiedDate = g.Max(a => a.NotifiedDate) })
                    .ToListAsync(cancellationToken);
                foreach (var row in rows)
                    result[(automationId, row.SubjectKey)] = row.NotifiedDate!.Value;
            }
        }

        return result;
    }

    private async Task PublishAsync(
        Guid companyId, SmartAlertAutomationState automation, IReadOnlyList<SmartAlertFinding> findings, CancellationToken cancellationToken)
    {
        var id = automation.Automation.Id;
        try
        {
            var text = SmartAlertNotificationTexts.Build(automation.Automation.Name, automation.Definition.CountText, findings);
            // Tek konulu bildirim konusuna göre etiketlenir: art arda gelen iki sipariş telefonda birbirinin yerine geçmez.
            var tag = findings.Count == 1 ? $"smart-alert-{id:N}-{findings[0].SubjectKey}" : $"smart-alert-{id:N}";
            await pushPublisher.PublishAsync(new PushNotificationMessage(
                companyId,
                SmartAlertPushTypes.CodeOf(automation.Definition.Code),
                text.Title,
                text.Body,
                $"{SmartAlertPushTypes.MenuUrl}?automation={id}",
                tag,
                EmailBody: text.EmailBody), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Uyarı listede durur; yalnız bildirimi (telefon, mail, SMS) gitmemiştir.
            logger.LogWarning(ex, "Akıllı Uyarılar: bildirim gönderilemedi. CompanyId={CompanyId}, AutomationId={AutomationId}", companyId, id);
        }
    }

    private static void Close(SmartAlert alert, DateTime now)
    {
        alert.ResolvedDate = now;
        alert.UpdatedDate = now;
    }

    private static SmartAlert Create(
        Guid companyId, SmartAlertAutomationState automation, string subjectKey, SmartAlertFinding finding, DateTime notifiedDate, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId,
        AutomationId = automation.Automation.Id,
        RuleCode = automation.Definition.Code,
        SubjectKey = subjectKey,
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

    private sealed record Pending(SmartAlertAutomationState Automation, string SubjectKey, SmartAlertDecision Decision)
    {
        public (Guid, string) Key => (Automation.Automation.Id, SubjectKey);
    }
}
