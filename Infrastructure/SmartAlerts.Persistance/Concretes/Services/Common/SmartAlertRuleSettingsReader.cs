using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Rules;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Uyarı durumunun şirketteki geçerli hâli: şirketin seçimi, yoksa varsayılan (açık, tanımdaki sınırlar, bütün ürünler).</summary>
public sealed record SmartAlertRuleState(
    SmartAlertRuleDefinition Definition,
    bool IsEnabled,
    IReadOnlyDictionary<string, int> Values,
    SmartAlertProductScope Products);

/// <summary>Şirketin uyarı seçimlerini tanımlarla birleştirir; ekran ve arka plan kontrolü aynı sonucu kullanır.</summary>
public sealed class SmartAlertRuleSettingsReader(
    ISmartAlertRepository<SmartAlertRuleSetting> settingRepository,
    ISmartAlertRepository<SmartAlertRuleValue> valueRepository,
    ISmartAlertRepository<SmartAlertRuleProduct> ruleProductRepository)
{
    public async Task<List<SmartAlertRuleState>> GetAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var settings = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(s => s.RuleCode, cancellationToken);
        var values = await valueRepository.GetWhere(v => v.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(v => (v.RuleCode, v.ParameterKey), v => v.Value, cancellationToken);
        var products = (await ruleProductRepository.GetWhere(p => p.CompanyId == companyId, tracking: false)
                .Select(p => new { p.RuleCode, p.ProductId })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.RuleCode, p => p.ProductId);

        // Tanımın sınırları sonradan daralırsa eski değer sınıra çekilir.
        return SmartAlertRuleCatalog.All
            .Select(rule => new SmartAlertRuleState(
                rule,
                settings.GetValueOrDefault(rule.Code)?.IsEnabled ?? true,
                rule.Parameters.ToDictionary(
                    p => p.Key,
                    p => Math.Clamp(values.GetValueOrDefault((rule.Code, p.Key), p.DefaultValue), p.MinValue, p.MaxValue)),
                new SmartAlertProductScope(settings.GetValueOrDefault(rule.Code)?.OnlySelectedProducts ?? false, products[rule.Code].ToHashSet())))
            .ToList();
    }
}
