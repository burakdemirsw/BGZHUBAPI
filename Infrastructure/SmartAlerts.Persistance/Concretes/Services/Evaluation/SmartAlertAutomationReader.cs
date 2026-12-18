using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Triggers;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>
/// Şirketin açık otomasyonlarını sınırları, seçili ürünleri ve müşteri listeleriyle okur. Seçili ürünler (bütün varyasyonlarıyla ya
/// da yalnız bazı varyasyonlarıyla), elle seçilenlerle seçilen ürün gruplarının o anki seçimlerinin birleşimidir.
/// </summary>
public sealed class SmartAlertAutomationReader(
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    ISmartAlertRepository<SmartAlertAutomationValue> valueRepository,
    ISmartAlertRepository<SmartAlertAutomationProduct> productRepository,
    ISmartAlertRepository<SmartAlertAutomationProductGroup> automationGroupRepository,
    ISmartAlertRepository<SmartAlertProductGroupItem> groupItemRepository,
    ISmartAlertRepository<SmartAlertBlacklistCustomer> customerRepository)
{
    /// <summary>
    /// Şirketin açık, bitiş tarihi geçmemiş otomasyonları; olayı artık tanımlı olmayan otomasyon gelmez. Başlamamış otomasyon da
    /// gelir (<see cref="SmartAlertAutomationState.HasStarted"/> false): ürün ve siparişlerin son hâli o beklerken de kaydedilir,
    /// başladığı gün önceki değişiklikler yeni sanılmaz.
    /// </summary>
    internal async Task<List<SmartAlertAutomationState>> GetEnabledAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var today = SmartAlertTime.Today();
        var automations = (await automationRepository
                .GetWhere(a => a.CompanyId == companyId && a.IsEnabled && (a.EndDate == null || a.EndDate >= today), tracking: false)
                .ToListAsync(cancellationToken))
            .Where(a => SmartAlertTriggerCatalog.Find(a.TriggerCode) is not null)
            .ToList();
        if (automations.Count == 0)
            return [];

        var ids = automations.Select(a => a.Id).ToList();
        var values = (await valueRepository.GetWhere(v => ids.Contains(v.AutomationId), tracking: false).ToListAsync(cancellationToken))
            .ToLookup(v => v.AutomationId);
        var products = (await productRepository.GetWhere(p => ids.Contains(p.AutomationId), tracking: false)
                .Select(p => new { p.AutomationId, p.ProductId, p.VariantId })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.AutomationId, p => new SmartAlertProductPick(p.ProductId, p.VariantId));
        var groupProducts = (await (
                    from link in automationGroupRepository.GetWhere(l => ids.Contains(l.AutomationId), tracking: false)
                    join item in groupItemRepository.GetAll(tracking: false) on link.GroupId equals item.GroupId
                    select new { link.AutomationId, item.ProductId, item.VariantId })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.AutomationId, p => new SmartAlertProductPick(p.ProductId, p.VariantId));

        var listIds = automations.Where(a => SmartAlertTriggerCatalog.Find(a.TriggerCode)!.Definition.CustomerList is not null).Select(a => a.Id).ToList();
        var customers = listIds.Count == 0
            ? Enumerable.Empty<SmartAlertBlacklistCustomer>().ToLookup(c => Guid.Empty)
            : (await customerRepository.GetWhere(c => c.AutomationId != null && listIds.Contains(c.AutomationId.Value), tracking: false)
                .ToListAsync(cancellationToken))
                .ToLookup(c => c.AutomationId!.Value);

        return automations
            .Select(a =>
            {
                var trigger = SmartAlertTriggerCatalog.Find(a.TriggerCode)!;
                return new SmartAlertAutomationState(
                    a,
                    trigger,
                    ValuesOf(trigger.Definition, values[a.Id]),
                    ScopeOf(a.OnlySelectedProducts, products[a.Id].Concat(groupProducts[a.Id]).ToList()),
                    customers.Contains(a.Id) ? new SmartAlertCustomerList(customers[a.Id]) : SmartAlertCustomerList.Empty,
                    SmartAlertSchedule.IsRunning(a, today));
            })
            .ToList();
    }

    private static SmartAlertProductScope ScopeOf(bool onlySelected, List<SmartAlertProductPick> picks)
    {
        var variants = picks.Where(p => p.VariantId is not null).ToList();
        return new SmartAlertProductScope(
            onlySelected,
            picks.Where(p => p.VariantId is null).Select(p => p.ProductId).ToHashSet(),
            variants.Select(p => p.VariantId!.Value).ToHashSet(),
            variants.Select(p => p.ProductId).ToHashSet());
    }

    /// <summary>Sınırların geçerli değeri: kayıtlı değer, yoksa varsayılan; tanımın sınırları sonradan daralırsa sınıra çekilir.</summary>
    internal static Dictionary<string, int> ValuesOf(SmartAlertTriggerDefinition definition, IEnumerable<SmartAlertAutomationValue> rows)
    {
        var saved = rows.GroupBy(r => r.ParameterKey).ToDictionary(g => g.Key, g => g.Last().Value);
        return definition.Parameters.ToDictionary(
            p => p.Key,
            p => Math.Clamp(saved.GetValueOrDefault(p.Key, p.DefaultValue), p.MinValue, p.MaxValue));
    }
}
