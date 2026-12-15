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
using SmartAlerts.Persistance.Context.Configurations;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertRuleService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertRepository<SmartAlertRuleSetting> settingRepository,
    ISmartAlertRepository<SmartAlertRuleValue> valueRepository,
    ISmartAlertRepository<SmartAlertRuleProduct> ruleProductRepository,
    ISmartAlertRepository<SmartAlertBlacklistCustomer> blacklistRepository,
    ISmartAlertProductRepository productRepository,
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
        // Aynı uyarı iki kez gelirse sonuncusu geçer.
        var items = (request.Rules ?? []).GroupBy(i => i.Code).Select(g => g.Last()).ToList();
        foreach (var item in items)
            Validate(item);
        var blacklist = items.Where(i => i.Customers is not null).Select(i => CleanCustomers(i)).LastOrDefault();

        var now = DateTime.UtcNow;
        var settings = await settingRepository.GetWhere(s => s.CompanyId == companyId).ToDictionaryAsync(s => s.RuleCode, cancellationToken);
        var values = await valueRepository.GetWhere(v => v.CompanyId == companyId)
            .ToDictionaryAsync(v => (v.RuleCode, v.ParameterKey), cancellationToken);
        var ruleProducts = (await ruleProductRepository.GetWhere(p => p.CompanyId == companyId).ToListAsync(cancellationToken)).ToLookup(p => p.RuleCode);
        foreach (var item in items)
            ValidateProducts(item, settings.GetValueOrDefault(item.Code), ruleProducts[item.Code].Count());
        await EnsureProductsExistAsync(companyId, items, cancellationToken);

        foreach (var item in items)
        {
            if (!settings.TryGetValue(item.Code, out var setting))
            {
                setting = new SmartAlertRuleSetting { Id = Guid.NewGuid(), CompanyId = companyId, RuleCode = item.Code, CreatedDate = now };
                await settingRepository.AddAsync(setting);
            }

            setting.IsEnabled = item.IsEnabled;
            setting.OnlySelectedProducts = item.OnlySelectedProducts ?? setting.OnlySelectedProducts;
            setting.UpdatedDate = now;
            if (item.ProductIds is not null)
                await SaveProductsAsync(companyId, item.Code, item.ProductIds, ruleProducts[item.Code].ToList(), now);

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

        if (blacklist is not null)
            await SaveCustomersAsync(companyId, blacklist, now, cancellationToken);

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

    /// <param name="setting">Uyarının kayıtlı seçimi; hiç kaydedilmediyse null.</param>
    /// <param name="savedCount">Uyarı için şu an seçili ürün sayısı.</param>
    private static void ValidateProducts(SaveSmartAlertRuleItem item, SmartAlertRuleSetting? setting, int savedCount)
    {
        var rule = SmartAlertRuleCatalog.Find(item.Code)!;
        if (rule.ProductSelection is null)
        {
            if (item.OnlySelectedProducts is not null || item.ProductIds is not null)
                throw SmartAlertErrors.ProductSelectionNotSupported(rule.Name);
            return;
        }

        var count = item.ProductIds?.Distinct().Count() ?? savedCount;
        if (count > SmartAlertRuleCatalog.MaxSelectedProducts)
            throw SmartAlertErrors.TooManyProducts(rule.Name, SmartAlertRuleCatalog.MaxSelectedProducts);

        var isOnlySelected = item.OnlySelectedProducts ?? setting?.OnlySelectedProducts ?? false;
        if (item.IsEnabled && isOnlySelected && count == 0)
            throw SmartAlertErrors.ProductRequired(rule.Name);
    }

    /// <summary>Kara listenin boşlukları atılmış hâli; geçersiz kayıtta hata fırlatır.</summary>
    private static List<SaveSmartAlertBlacklistCustomer> CleanCustomers(SaveSmartAlertRuleItem item)
    {
        var rule = SmartAlertRuleCatalog.Find(item.Code)!;
        if (rule.CustomerList is null)
            throw SmartAlertErrors.CustomerListNotSupported(rule.Name);
        if (item.Customers!.Count > SmartAlertRuleCatalog.MaxBlacklistCustomers)
            throw SmartAlertErrors.TooManyCustomers(SmartAlertRuleCatalog.MaxBlacklistCustomers);

        return item.Customers.Select(customer =>
        {
            var name = SmartAlertText.Clean(customer.FullName, SmartAlertColumnLengths.CustomerName) ?? throw SmartAlertErrors.CustomerNameRequired;
            var phone = SmartAlertText.Clean(customer.Phone, SmartAlertColumnLengths.Phone);
            var email = SmartAlertText.Clean(customer.Email, SmartAlertColumnLengths.Email);
            if (phone is null && email is null)
                throw SmartAlertErrors.CustomerContactRequired(name);
            if (phone is not null && SmartAlertBlacklist.PhoneKey(phone) is null)
                throw SmartAlertErrors.CustomerPhoneInvalid(name);
            if (email is not null && SmartAlertBlacklist.EmailKey(email) is null)
                throw SmartAlertErrors.CustomerEmailInvalid(name);

            return new SaveSmartAlertBlacklistCustomer(
                customer.Id, name, phone, email, SmartAlertText.Clean(customer.Note, SmartAlertColumnLengths.CustomerNote));
        }).ToList();
    }

    /// <summary>
    /// Kara listeyi verilen listeyle değiştirir: kimliği tutan kayıt güncellenir, listede olmayan silinir (siparişlerdeki eşleşmesi
    /// boşalır, uyarısı sona erer), kalanlar eklenir.
    /// </summary>
    private async Task SaveCustomersAsync(Guid companyId, List<SaveSmartAlertBlacklistCustomer> customers, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await blacklistRepository.GetWhere(c => c.CompanyId == companyId).ToDictionaryAsync(c => c.Id, cancellationToken);
        var kept = new HashSet<Guid>();
        foreach (var customer in customers)
        {
            if (customer.Id is { } id && saved.TryGetValue(id, out var row) && kept.Add(id))
            {
                if (row.FullName == customer.FullName && row.Phone == customer.Phone && row.Email == customer.Email && row.Note == customer.Note)
                    continue;
            }
            else
            {
                row = new SmartAlertBlacklistCustomer { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
                await blacklistRepository.AddAsync(row);
            }

            row.FullName = customer.FullName!;
            row.Phone = customer.Phone;
            row.Email = customer.Email;
            row.Note = customer.Note;
            row.UpdatedDate = now;
        }

        blacklistRepository.RemoveRange(saved.Values.Where(c => !kept.Contains(c.Id)));
    }

    private async Task EnsureProductsExistAsync(Guid companyId, List<SaveSmartAlertRuleItem> items, CancellationToken cancellationToken)
    {
        var productIds = items.SelectMany(i => i.ProductIds ?? []).Distinct().ToList();
        if (productIds.Count > 0 && (await productRepository.GetSummariesAsync(companyId, productIds, cancellationToken)).Count != productIds.Count)
            throw SmartAlertErrors.ProductNotFound;
    }

    private async Task SaveProductsAsync(Guid companyId, string ruleCode, List<Guid> productIds, List<SmartAlertRuleProduct> saved, DateTime now)
    {
        var selected = productIds.ToHashSet();
        ruleProductRepository.RemoveRange(saved.Where(p => !selected.Contains(p.ProductId)));
        selected.ExceptWith(saved.Select(p => p.ProductId));
        await ruleProductRepository.AddRangeAsync(selected.Select(id => new SmartAlertRuleProduct
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            RuleCode = ruleCode,
            ProductId = id,
            CreatedDate = now,
            UpdatedDate = now
        }));
    }

    private async Task<List<SmartAlertRuleResponse>> BuildAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var selectedIds = await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false)
            .Select(s => s.CompanyExtensionId)
            .ToListAsync(cancellationToken);
        var channels = await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken);
        var selected = channels.Where(c => selectedIds.Contains(c.CompanyExtensionId)).ToList();
        var hasReturnClaims = await referenceRepository.HasReturnClaimsAsync(companyId, cancellationToken);
        var states = await ruleSettingsReader.GetAsync(companyId, cancellationToken);
        var products = await GetSelectedProductsAsync(companyId, states, channels, cancellationToken);
        var customers = states.Any(s => s.Definition.CustomerList is not null)
            ? await blacklistRepository.GetWhere(c => c.CompanyId == companyId, tracking: false)
                .OrderBy(c => c.FullName)
                .Select(c => new SmartAlertBlacklistCustomerResponse(c.Id, c.FullName, c.Phone, c.Email, c.Note))
                .ToListAsync(cancellationToken)
            : [];

        return states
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
                        .ToList(),
                    MapProductSelection(state, products),
                    rule.CustomerList is { } list
                        ? new SmartAlertRuleCustomerListResponse(list.Label, list.Description, SmartAlertRuleCatalog.MaxBlacklistCustomers, customers)
                        : null);
            })
            .ToList();
    }

    /// <summary>Uyarılar için elle seçilmiş bütün ürünler, ada göre sıralı.</summary>
    private async Task<List<SmartAlertProductResponse>> GetSelectedProductsAsync(
        Guid companyId, List<SmartAlertRuleState> states, List<SmartAlertChannel> channels, CancellationToken cancellationToken)
    {
        var productIds = states.SelectMany(s => s.Products.SelectedIds).Distinct().ToList();
        if (productIds.Count == 0)
            return [];

        var siteNames = channels.ToDictionary(c => c.CompanyExtensionId, c => c.Name);
        return (await productRepository.GetSummariesAsync(companyId, productIds, cancellationToken))
            .Select(p => SmartAlertProductService.Map(p, siteNames.GetValueOrDefault(p.CompanyExtensionId)))
            .ToList();
    }

    private static SmartAlertRuleProductSelectionResponse? MapProductSelection(SmartAlertRuleState state, List<SmartAlertProductResponse> products)
        => state.Definition.ProductSelection is not { } selection
            ? null
            : new SmartAlertRuleProductSelectionResponse(
                selection.Default,
                selection.OnlySelected,
                selection.AddsToDefault,
                state.Products.OnlySelected,
                SmartAlertRuleCatalog.MaxSelectedProducts,
                products.Where(p => state.Products.SelectedIds.Contains(p.Id)).ToList());
}
