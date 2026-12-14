using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Domain.Exceptions;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Rules;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertRuleService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertRepository<SmartAlertRuleSetting> settingRepository,
    ISmartAlertRepository<SmartAlertRuleValue> valueRepository,
    SmartAlertRuleSettingsReader ruleSettingsReader,
    SmartAlertProductReader productReader) : ISmartAlertRuleService
{
    /// <inheritdoc />
    public async Task<List<SmartAlertRuleResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
        => await BuildAsync(await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<List<SmartAlertRuleResponse>> SaveAsync(Guid userId, SaveSmartAlertRulesRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var items = request.Rules ?? [];
        foreach (var item in items)
            Validate(item);

        var now = DateTime.UtcNow;
        var settings = await settingRepository.GetWhere(s => s.CompanyId == companyId).ToDictionaryAsync(s => s.RuleCode, cancellationToken);
        var values = await valueRepository.GetWhere(v => v.CompanyId == companyId)
            .ToDictionaryAsync(v => (v.RuleCode, v.ParameterKey), cancellationToken);

        // Aynı uyarı iki kez gelirse sonuncusu geçer.
        foreach (var item in items.GroupBy(i => i.Code).Select(g => g.Last()))
        {
            if (!settings.TryGetValue(item.Code, out var setting))
            {
                setting = new SmartAlertRuleSetting { Id = Guid.NewGuid(), CompanyId = companyId, RuleCode = item.Code, CreatedDate = now };
                await settingRepository.AddAsync(setting);
            }

            setting.IsEnabled = item.IsEnabled;
            setting.UpdatedDate = now;

            foreach (var (key, value) in item.Values ?? [])
            {
                if (!values.TryGetValue((item.Code, key), out var row))
                {
                    row = new SmartAlertRuleValue { Id = Guid.NewGuid(), CompanyId = companyId, RuleCode = item.Code, ParameterKey = key, CreatedDate = now };
                    await valueRepository.AddAsync(row);
                }

                row.Value = value;
                row.UpdatedDate = now;
            }
        }

        await settingRepository.SaveChangesAsync();
        return await BuildAsync(companyId, cancellationToken);
    }

    private static void Validate(SaveSmartAlertRuleItem item)
    {
        var rule = SmartAlertRuleCatalog.Find(item.Code) ?? throw SmartAlertErrors.RuleNotFound(item.Code);
        foreach (var (key, value) in item.Values ?? [])
        {
            var parameter = rule.Parameters.FirstOrDefault(p => p.Key == key) ?? throw SmartAlertErrors.ParameterNotFound(key);
            if (value < parameter.MinValue || value > parameter.MaxValue)
                throw SmartAlertErrors.ParameterOutOfRange(parameter.Label, parameter.MinValue, parameter.MaxValue);
        }
    }

    private async Task<List<SmartAlertRuleResponse>> BuildAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var selectedIds = await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false)
            .Select(s => s.CompanyExtensionId)
            .ToListAsync(cancellationToken);
        var selected = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .Where(c => selectedIds.Contains(c.CompanyExtensionId))
            .ToList();
        var hasReturnClaims = await referenceRepository.HasReturnClaimsAsync(companyId, cancellationToken);

        return (await ruleSettingsReader.GetAsync(companyId, cancellationToken))
            .Select(state =>
            {
                var rule = state.Definition;
                var missing = SmartAlertRuleAvailability.GetMissing(rule.Requirement, selected, productReader, hasReturnClaims);
                return new SmartAlertRuleResponse(
                    rule.Code,
                    rule.Name,
                    rule.Description,
                    rule.Icon,
                    state.IsEnabled,
                    missing is null,
                    missing,
                    rule.Parameters
                        .Select(p => new SmartAlertRuleParameterResponse(
                            p.Key, p.Label, p.Unit, p.Description, p.DefaultValue, p.MinValue, p.MaxValue, state.Values[p.Key]))
                        .ToList());
            })
            .ToList();
    }
}
