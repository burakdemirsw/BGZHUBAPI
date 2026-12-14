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

/// <summary>Uyarı durumunun şirketteki geçerli hâli: şirketin seçimi, yoksa varsayılan (açık, tanımdaki sınırlar).</summary>
public sealed record SmartAlertRuleState(SmartAlertRuleDefinition Definition, bool IsEnabled, IReadOnlyDictionary<string, int> Values);

/// <summary>Şirketin uyarı seçimlerini tanımlarla birleştirir; ekran ve arka plan kontrolü aynı sonucu kullanır.</summary>
public sealed class SmartAlertRuleSettingsReader(
    ISmartAlertRepository<SmartAlertRuleSetting> settingRepository,
    ISmartAlertRepository<SmartAlertRuleValue> valueRepository)
{
    public async Task<List<SmartAlertRuleState>> GetAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var enabled = await settingRepository.GetWhere(s => s.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(s => s.RuleCode, s => s.IsEnabled, cancellationToken);
        var values = await valueRepository.GetWhere(v => v.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(v => (v.RuleCode, v.ParameterKey), v => v.Value, cancellationToken);

        // Tanımın sınırları sonradan daralırsa eski değer sınıra çekilir.
        return SmartAlertRuleCatalog.All
            .Select(rule => new SmartAlertRuleState(
                rule,
                enabled.GetValueOrDefault(rule.Code, true),
                rule.Parameters.ToDictionary(
                    p => p.Key,
                    p => Math.Clamp(values.GetValueOrDefault((rule.Code, p.Key), p.DefaultValue), p.MinValue, p.MaxValue))))
            .ToList();
    }
}
