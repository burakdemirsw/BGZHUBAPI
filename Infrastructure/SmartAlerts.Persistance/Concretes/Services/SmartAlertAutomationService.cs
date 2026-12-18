using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Domain.Exceptions;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Evaluation;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Triggers;
using SmartAlerts.Persistance.Context.Configurations;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertAutomationService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    ISmartAlertRepository<SmartAlertAutomationValue> valueRepository,
    ISmartAlertRepository<SmartAlertAutomationProduct> automationProductRepository,
    ISmartAlertRepository<SmartAlertAutomationProductGroup> automationGroupRepository,
    ISmartAlertRepository<SmartAlertProductGroup> groupRepository,
    ISmartAlertRepository<SmartAlertProductGroupItem> groupItemRepository,
    ISmartAlertRepository<SmartAlertBlacklistCustomer> customerRepository,
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertProductRepository productRepository,
    SmartAlertExpiry expiry,
    IMailOutbox mailOutbox) : ISmartAlertAutomationService
{
    private const string Separator = " · ";

    /// <inheritdoc />
    public SmartAlertCatalogResponse GetCatalog() => new(
        SmartAlertTriggerCatalog.Subjects
            .Select(subject => new SmartAlertSubjectResponse(
                subject.Code,
                subject.Name,
                subject.Description,
                subject.Icon,
                SmartAlertTriggerCatalog.All
                    .Select(t => t.Definition)
                    .Where(d => d.SubjectCode == subject.Code)
                    .Select(d => new SmartAlertTriggerResponse(d.Code, d.Name, d.Description, d.Icon, d.Parameters.ToList(), d.ProductSelection, d.CustomerList))
                    .ToList()))
            .ToList(),
        SmartAlertTriggerCatalog.MaxAutomations,
        SmartAlertTriggerCatalog.MaxSelectedProducts,
        SmartAlertTriggerCatalog.MaxCustomers,
        SmartAlertTriggerCatalog.MaxScheduleDays);

    /// <inheritdoc />
    public async Task<List<SmartAlertAutomationResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        await expiry.ResolveExpiredAsync(companyId, cancellationToken);

        var automations = (await automationRepository.GetWhere(a => a.CompanyId == companyId, tracking: false)
                .OrderBy(a => a.CreatedDate)
                .ToListAsync(cancellationToken))
            .Where(a => SmartAlertTriggerCatalog.Find(a.TriggerCode) is not null)
            .ToList();
        return await BuildAsync(companyId, automations, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SmartAlertAutomationResponse> SaveAsync(Guid userId, SaveSmartAlertAutomationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var automation = request.Id is { } id ? await FindAsync(companyId, id) : null;
        var trigger = SmartAlertTriggerCatalog.Find(automation?.TriggerCode ?? request.TriggerCode?.Trim())
                      ?? throw SmartAlertErrors.TriggerNotFound(request.TriggerCode ?? string.Empty);
        var definition = trigger.Definition;
        if (automation is null && await automationRepository.GetWhere(a => a.CompanyId == companyId, tracking: false).CountAsync(cancellationToken)
                >= SmartAlertTriggerCatalog.MaxAutomations)
            throw SmartAlertErrors.TooManyAutomations(SmartAlertTriggerCatalog.MaxAutomations);

        var values = ValidateValues(definition, request.Values);
        var picks = await ValidateProductsAsync(companyId, definition, request, cancellationToken);
        var groupIds = await ValidateGroupsAsync(companyId, definition, request, picks.Count, cancellationToken);
        var customers = ValidateCustomers(definition, request.Customers);
        var today = SmartAlertTime.Today();
        ValidateSchedule(request, automation, today);

        var now = DateTime.UtcNow;
        var isNew = automation is null;
        if (automation is null)
        {
            automation = new SmartAlertAutomation
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                TriggerCode = definition.Code,
                CreatedDate = now
            };
            await automationRepository.AddAsync(automation);
        }

        automation.Name = SmartAlertText.Clean(request.Name, SmartAlertColumnLengths.AutomationName) ?? definition.Name;
        automation.IsEnabled = request.IsEnabled;
        automation.OnlySelectedProducts = definition.ProductSelection is not null && request.OnlySelectedProducts;
        automation.StartDate = request.StartDate;
        automation.EndDate = request.EndDate;
        automation.UpdatedDate = now;

        await SaveValuesAsync(automation.Id, values, now, cancellationToken);
        await SaveProductsAsync(automation.Id, picks, now, cancellationToken);
        await SaveGroupsAsync(automation.Id, groupIds, now, cancellationToken);
        if (customers is not null)
            await SaveCustomersAsync(companyId, automation.Id, customers, now, cancellationToken);
        // Kapatılan ya da tarihi bugünü kapsamayan otomasyonun süren uyarıları sona erer.
        if (!SmartAlertSchedule.IsRunning(automation, today))
            await ResolveOpenAlertsAsync(automation.Id, now, cancellationToken);

        await automationRepository.SaveChangesAsync();
        var response = (await BuildAsync(companyId, [automation], cancellationToken)).Single();
        if (isNew)
            await mailOutbox.EnqueueAsync(CreatedMail(companyId, response), cancellationToken);
        return response;
    }

    private static AccountMail CreatedMail(Guid companyId, SmartAlertAutomationResponse automation) =>
        new(companyId, MailTemplateCodes.AutomationCreated, new Dictionary<string, string>
        {
            [MailVariables.AutomationName] = automation.Name,
            [MailVariables.AutomationTrigger] = automation.TriggerName,
            [MailVariables.AutomationSummary] = automation.Summary,
            [MailVariables.AutomationStatus] = automation.IsEnabled ? "Açık" : "Kapalı"
        }, $"AUTOMATION:{automation.Id:N}");

    /// <inheritdoc />
    public async Task<SmartAlertAutomationResponse> SetEnabledAsync(
        Guid userId, SetSmartAlertAutomationEnabledRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var automation = await FindAsync(companyId, request.Id);
        // Tarih zorunlu olmadan önce kurulan otomasyon tarihsiz açılmaz (kapalıyken kapatmak, açıkken açık kalmak serbesttir).
        if (request.IsEnabled && !automation.IsEnabled && (automation.StartDate is null || automation.EndDate is null))
            throw SmartAlertErrors.ScheduleMissing;
        if (automation.IsEnabled != request.IsEnabled)
        {
            var now = DateTime.UtcNow;
            automation.IsEnabled = request.IsEnabled;
            automation.UpdatedDate = now;
            if (!request.IsEnabled)
                await ResolveOpenAlertsAsync(automation.Id, now, cancellationToken);
            await automationRepository.SaveChangesAsync();
        }

        return (await BuildAsync(companyId, [automation], cancellationToken)).Single();
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, DeleteSmartAlertAutomationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var automation = await FindAsync(companyId, request.Id);

        // Geçmiş uyarılar listede kalır (otomasyonu boşalır); süren uyarılar sona erer. Sınırlar, ürünler, grup seçimi (gruplar
        // kalır) ve müşteri listesi otomasyonla birlikte silinir (veritabanında ON DELETE CASCADE).
        await ResolveOpenAlertsAsync(automation.Id, DateTime.UtcNow, cancellationToken);
        automationRepository.Remove(automation);
        await automationRepository.SaveChangesAsync();
    }

    private async Task<SmartAlertAutomation> FindAsync(Guid companyId, Guid id)
        => await automationRepository.GetSingleAsync(a => a.Id == id && a.CompanyId == companyId) ?? throw SmartAlertErrors.AutomationNotFound;

    /// <summary>Bütün sınırların değeri: gelen değer, yoksa varsayılan.</summary>
    private static Dictionary<string, int> ValidateValues(SmartAlertTriggerDefinition definition, Dictionary<string, int>? values)
    {
        foreach (var (key, value) in values ?? [])
        {
            var parameter = definition.Parameters.FirstOrDefault(p => p.Key == key) ?? throw SmartAlertErrors.ParameterNotFound(key);
            if (value < parameter.MinValue || value > parameter.MaxValue)
                throw SmartAlertErrors.ParameterOutOfRange(parameter.Label, parameter.MinValue, parameter.MaxValue);
        }

        return definition.Parameters.ToDictionary(p => p.Key, p => values?.GetValueOrDefault(p.Key, p.DefaultValue) ?? p.DefaultValue);
    }

    /// <summary>
    /// Başlangıç ve bitiş zorunludur; bitiş başlangıçtan önce ve başlangıçtan <see cref="SmartAlertTriggerCatalog.MaxScheduleDays"/> günden
    /// sonra olamaz. Yeni yazılan bitiş geçmiş gün olamaz (süresi dolan otomasyonun öbür bilgileri düzeltilebilir).
    /// </summary>
    private static void ValidateSchedule(SaveSmartAlertAutomationRequest request, SmartAlertAutomation? automation, DateOnly today)
    {
        if (request.StartDate is not { } startDate || request.EndDate is not { } endDate)
            throw SmartAlertErrors.ScheduleRequired;
        if (endDate < startDate)
            throw SmartAlertErrors.EndDateBeforeStart;
        if (endDate > startDate.AddDays(SmartAlertTriggerCatalog.MaxScheduleDays))
            throw SmartAlertErrors.ScheduleTooLong(SmartAlertTriggerCatalog.MaxScheduleDays);
        if (endDate < today && endDate != automation?.EndDate)
            throw SmartAlertErrors.EndDatePassed;
    }

    /// <summary>Elle seçilen ürünler (bütün varyasyonlarıyla) ve tek tek seçilen varyasyonlar; ürüne bakmayan olayda boş.</summary>
    private async Task<List<SmartAlertProductPick>> ValidateProductsAsync(
        Guid companyId, SmartAlertTriggerDefinition definition, SaveSmartAlertAutomationRequest request, CancellationToken cancellationToken)
    {
        var count = (request.ProductIds?.Count ?? 0) + (request.VariantIds?.Count ?? 0);
        if (definition.ProductSelection is null)
        {
            if (request.OnlySelectedProducts || count > 0)
                throw SmartAlertErrors.ProductSelectionNotSupported(definition.Name);
            return [];
        }

        if (count > SmartAlertTriggerCatalog.MaxSelectedProducts)
            throw SmartAlertErrors.TooManyProducts(SmartAlertTriggerCatalog.MaxSelectedProducts);

        return await SmartAlertProductPicks.ValidateAsync(productRepository, companyId, request.ProductIds, request.VariantIds, cancellationToken);
    }

    /// <summary>
    /// Seçilen ürün grupları; ürüne bakmayan olayda boş. Yalnız seçilenlere bakılırken ürün ya da gruptan en az biri seçilmelidir.
    /// </summary>
    private async Task<List<Guid>> ValidateGroupsAsync(
        Guid companyId, SmartAlertTriggerDefinition definition, SaveSmartAlertAutomationRequest request, int productCount,
        CancellationToken cancellationToken)
    {
        var groupIds = (request.ProductGroupIds ?? []).Distinct().ToList();
        if (definition.ProductSelection is null)
        {
            if (groupIds.Count > 0)
                throw SmartAlertErrors.ProductSelectionNotSupported(definition.Name);
            return [];
        }

        if (request.OnlySelectedProducts && productCount == 0 && groupIds.Count == 0)
            throw SmartAlertErrors.ProductRequired;
        if (groupIds.Count > 0
            && await groupRepository.GetWhere(g => g.CompanyId == companyId && groupIds.Contains(g.Id), tracking: false).CountAsync(cancellationToken) != groupIds.Count)
            throw SmartAlertErrors.ProductGroupNotFound;

        return groupIds;
    }

    /// <summary>Müşteri listesinin boşlukları atılmış hâli; listeye bakmayan olayda null.</summary>
    private static List<SaveSmartAlertCustomer>? ValidateCustomers(SmartAlertTriggerDefinition definition, List<SaveSmartAlertCustomer>? customers)
    {
        if (definition.CustomerList is null)
        {
            if (customers is { Count: > 0 })
                throw SmartAlertErrors.CustomerListNotSupported(definition.Name);
            return null;
        }

        if (customers is null || customers.Count == 0)
            throw SmartAlertErrors.CustomerRequired;
        if (customers.Count > SmartAlertTriggerCatalog.MaxCustomers)
            throw SmartAlertErrors.TooManyCustomers(SmartAlertTriggerCatalog.MaxCustomers);

        return customers.Select(customer =>
        {
            var name = SmartAlertText.Clean(customer.FullName, SmartAlertColumnLengths.CustomerName) ?? throw SmartAlertErrors.CustomerNameRequired;
            var phone = SmartAlertText.Clean(customer.Phone, SmartAlertColumnLengths.Phone);
            var email = SmartAlertText.Clean(customer.Email, SmartAlertColumnLengths.Email);
            if (phone is null && email is null)
                throw SmartAlertErrors.CustomerContactRequired(name);
            if (phone is not null && SmartAlertCustomerList.PhoneKey(phone) is null)
                throw SmartAlertErrors.CustomerPhoneInvalid(name);
            if (email is not null && SmartAlertCustomerList.EmailKey(email) is null)
                throw SmartAlertErrors.CustomerEmailInvalid(name);

            return new SaveSmartAlertCustomer(customer.Id, name, phone, email, SmartAlertText.Clean(customer.Note, SmartAlertColumnLengths.CustomerNote));
        }).ToList();
    }

    private async Task SaveValuesAsync(Guid automationId, Dictionary<string, int> values, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await valueRepository.GetWhere(v => v.AutomationId == automationId).ToListAsync(cancellationToken);
        valueRepository.RemoveRange(saved.Where(v => !values.ContainsKey(v.ParameterKey)));
        foreach (var (key, value) in values)
        {
            var row = saved.FirstOrDefault(v => v.ParameterKey == key);
            if (row is null)
            {
                row = new SmartAlertAutomationValue { Id = Guid.NewGuid(), AutomationId = automationId, ParameterKey = key, CreatedDate = now };
                await valueRepository.AddAsync(row);
            }
            else if (row.Value == value)
            {
                continue;
            }

            row.Value = value;
            row.UpdatedDate = now;
        }
    }

    private async Task SaveProductsAsync(Guid automationId, List<SmartAlertProductPick> picks, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await automationProductRepository.GetWhere(p => p.AutomationId == automationId).ToListAsync(cancellationToken);
        var selected = picks.ToHashSet();
        automationProductRepository.RemoveRange(saved.Where(p => !selected.Contains(new SmartAlertProductPick(p.ProductId, p.VariantId))));
        selected.ExceptWith(saved.Select(p => new SmartAlertProductPick(p.ProductId, p.VariantId)));
        await automationProductRepository.AddRangeAsync(selected.Select(pick => new SmartAlertAutomationProduct
        {
            Id = Guid.NewGuid(),
            AutomationId = automationId,
            ProductId = pick.ProductId,
            VariantId = pick.VariantId,
            CreatedDate = now,
            UpdatedDate = now
        }));
    }

    private async Task SaveGroupsAsync(Guid automationId, List<Guid> groupIds, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await automationGroupRepository.GetWhere(g => g.AutomationId == automationId).ToListAsync(cancellationToken);
        var selected = groupIds.ToHashSet();
        automationGroupRepository.RemoveRange(saved.Where(g => !selected.Contains(g.GroupId)));
        selected.ExceptWith(saved.Select(g => g.GroupId));
        await automationGroupRepository.AddRangeAsync(selected.Select(id => new SmartAlertAutomationProductGroup
        {
            Id = Guid.NewGuid(),
            AutomationId = automationId,
            GroupId = id,
            CreatedDate = now,
            UpdatedDate = now
        }));
    }

    /// <summary>
    /// Müşteri listesini verilen listeyle değiştirir: kimliği tutan kayıt güncellenir, listede olmayan silinir, kalanlar eklenir.
    /// </summary>
    private async Task SaveCustomersAsync(
        Guid companyId, Guid automationId, List<SaveSmartAlertCustomer> customers, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await customerRepository.GetWhere(c => c.CompanyId == companyId && c.AutomationId == automationId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);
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
                row = new SmartAlertBlacklistCustomer { Id = Guid.NewGuid(), CompanyId = companyId, AutomationId = automationId, CreatedDate = now };
                await customerRepository.AddAsync(row);
            }

            row.FullName = customer.FullName!;
            row.Phone = customer.Phone;
            row.Email = customer.Email;
            row.Note = customer.Note;
            row.UpdatedDate = now;
        }

        customerRepository.RemoveRange(saved.Values.Where(c => !kept.Contains(c.Id)));
    }

    private async Task ResolveOpenAlertsAsync(Guid automationId, DateTime now, CancellationToken cancellationToken)
    {
        var open = await alertRepository.GetWhere(a => a.AutomationId == automationId && a.ResolvedDate == null).ToListAsync(cancellationToken);
        foreach (var alert in open)
        {
            alert.ResolvedDate = now;
            alert.UpdatedDate = now;
        }
    }

    private async Task<List<SmartAlertAutomationResponse>> BuildAsync(
        Guid companyId, List<SmartAlertAutomation> automations, CancellationToken cancellationToken)
    {
        if (automations.Count == 0)
            return [];

        var ids = automations.Select(a => a.Id).ToList();
        var values = (await valueRepository.GetWhere(v => ids.Contains(v.AutomationId), tracking: false).ToListAsync(cancellationToken))
            .ToLookup(v => v.AutomationId);
        var selections = (await automationProductRepository.GetWhere(p => ids.Contains(p.AutomationId), tracking: false)
                .Select(p => new { p.AutomationId, p.ProductId, p.VariantId })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.AutomationId, p => new SmartAlertProductPick(p.ProductId, p.VariantId));
        var groupLinks = await (
                from link in automationGroupRepository.GetWhere(l => ids.Contains(l.AutomationId), tracking: false)
                join g in groupRepository.GetAll(tracking: false) on link.GroupId equals g.Id
                select new { link.AutomationId, g.Id, g.Name })
            .ToListAsync(cancellationToken);
        var linkedGroupIds = groupLinks.Select(l => l.Id).Distinct().ToList();
        var groupSizes = linkedGroupIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await groupItemRepository.GetWhere(i => linkedGroupIds.Contains(i.GroupId), tracking: false)
                .GroupBy(i => i.GroupId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
        var groups = groupLinks
            .OrderBy(l => l.Name)
            .ToLookup(l => l.AutomationId, l => new SmartAlertProductGroupRef(l.Id, l.Name, groupSizes.GetValueOrDefault(l.Id)));
        var customers = (await customerRepository.GetWhere(c => c.CompanyId == companyId && c.AutomationId != null && ids.Contains(c.AutomationId.Value), tracking: false)
                .OrderBy(c => c.FullName)
                .ToListAsync(cancellationToken))
            .ToLookup(c => c.AutomationId!.Value);
        var alertStats = (await alertRepository.GetWhere(a => a.CompanyId == companyId && a.AutomationId != null && ids.Contains(a.AutomationId.Value), tracking: false)
                .GroupBy(a => a.AutomationId!.Value)
                .Select(g => new
                {
                    AutomationId = g.Key,
                    OpenCount = g.Count(a => a.ResolvedDate == null && a.DismissedDate == null),
                    LastDate = g.Max(a => (DateTime?)a.CreatedDate)
                })
                .ToListAsync(cancellationToken))
            .ToDictionary(s => s.AutomationId);

        var siteNames = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .ToDictionary(c => c.CompanyExtensionId, c => c.Name);
        var products = (await SmartAlertProductPicks.DescribeAsync(
                productRepository, companyId, selections.SelectMany(g => g).Distinct().ToList(), siteNames, cancellationToken))
            .ToDictionary(p => new SmartAlertProductPick(p.Id, p.VariantId));
        var today = SmartAlertTime.Today();

        return automations
            .Select(a =>
            {
                var definition = SmartAlertTriggerCatalog.Find(a.TriggerCode)!.Definition;
                var automationValues = SmartAlertAutomationReader.ValuesOf(definition, values[a.Id]);
                // Sözlük ekleme sırasını korur: ürün adına, sonra varyasyonun sitedeki sırasına göre.
                var own = selections[a.Id].ToHashSet();
                var selected = products.Where(p => own.Contains(p.Key)).Select(p => p.Value).ToList();
                var selectedGroups = groups[a.Id].ToList();
                var list = customers[a.Id].Select(c => new SmartAlertCustomerResponse(c.Id, c.FullName, c.Phone, c.Email, c.Note)).ToList();
                var stats = alertStats.GetValueOrDefault(a.Id);
                return new SmartAlertAutomationResponse(
                    a.Id,
                    a.Name,
                    definition.SubjectCode,
                    definition.Code,
                    definition.Name,
                    definition.Icon,
                    a.IsEnabled,
                    Summarize(a, definition, automationValues, selected, selectedGroups, list.Count),
                    automationValues,
                    a.OnlySelectedProducts,
                    selected,
                    selectedGroups,
                    list,
                    a.StartDate,
                    a.EndDate,
                    SmartAlertSchedule.StatusOf(a, today),
                    stats?.OpenCount ?? 0,
                    stats?.LastDate,
                    a.CreatedDate);
            })
            .ToList();
    }

    /// <summary>
    /// Koşulların kısa yazılışı: sınırlar, ürün seçimi, müşteri listesi, tarihler ("Stok sınırı: 5 adet · Bütün ürünler", "… · Ürün
    /// grubu: Çok Satanlar, 3 ürün · Başlangıç: 20.12.2026 · Bitiş: 31.12.2026").
    /// </summary>
    private static string Summarize(
        SmartAlertAutomation automation, SmartAlertTriggerDefinition definition, Dictionary<string, int> values, List<SmartAlertProductResponse> products,
        List<SmartAlertProductGroupRef> groups, int customerCount)
    {
        var parts = definition.Parameters
            .Select(p => p.Unit == "%"
                ? $"{p.Label}: %{SmartAlertText.Count(values[p.Key])}"
                : $"{p.Label}: {SmartAlertText.Count(values[p.Key])} {p.Unit}")
            .ToList();
        if (definition.ProductSelection is { } selection)
            parts.Add(automation.OnlySelectedProducts
                ? $"{(groups.Count > 0 ? selection.Groups : selection.OnlySelected).Label}: {SelectionText(products, groups)}"
                : selection.Default.Label);
        if (definition.CustomerList is not null)
            parts.Add($"{SmartAlertText.Count(customerCount)} müşteri");
        if (automation.StartDate is { } startDate)
            parts.Add($"Başlangıç: {SmartAlertText.Date(startDate)}");
        if (automation.EndDate is { } endDate)
            parts.Add($"Bitiş: {SmartAlertText.Date(endDate)}");
        return string.Join(Separator, parts);
    }

    /// <summary>
    /// Seçimin kısa yazılışı: grupların adı, tek tek seçilen ürün ve varyasyon sayısı ("Çok Satanlar, Yeni Sezon, 3 ürün, 2 varyasyon").
    /// </summary>
    private static string SelectionText(List<SmartAlertProductResponse> products, List<SmartAlertProductGroupRef> groups)
    {
        var items = groups.Select(g => g.Name).ToList();
        var productCount = products.Count(p => p.VariantId is null);
        var variantCount = products.Count - productCount;
        if (productCount > 0 || (variantCount == 0 && items.Count == 0))
            items.Add($"{SmartAlertText.Count(productCount)} ürün");
        if (variantCount > 0)
            items.Add($"{SmartAlertText.Count(variantCount)} varyasyon");
        return string.Join(", ", items);
    }
}
