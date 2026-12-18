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
using SmartAlerts.Persistance.Context.Configurations;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertProductGroupService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertProductGroup> groupRepository,
    ISmartAlertRepository<SmartAlertProductGroupItem> itemRepository,
    ISmartAlertRepository<SmartAlertAutomationProductGroup> automationGroupRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    ISmartAlertProductRepository productRepository) : ISmartAlertProductGroupService
{
    /// <summary>Şirketin kurabileceği en fazla grup.</summary>
    internal const int MaxGroups = 50;

    /// <summary>Bir gruptaki en fazla seçim (ürün ya da tek tek seçilen varyasyon).</summary>
    internal const int MaxProducts = 1000;

    /// <inheritdoc />
    public async Task<SmartAlertProductGroupListResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var groups = await groupRepository.GetWhere(g => g.CompanyId == companyId, tracking: false)
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);

        var ids = groups.Select(g => g.Id).ToList();
        var counts = await CountProductsAsync(ids, cancellationToken);
        var usage = await AutomationNamesAsync(ids, cancellationToken);

        return new SmartAlertProductGroupListResponse(
            groups.Select(g => Summary(g, counts.GetValueOrDefault(g.Id), usage)).ToList(),
            MaxGroups,
            MaxProducts);
    }

    /// <inheritdoc />
    public async Task<SmartAlertProductGroupResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var group = await FindAsync(companyId, id, tracking: false);

        var picks = (await itemRepository.GetWhere(i => i.GroupId == group.Id, tracking: false)
                .Select(i => new { i.ProductId, i.VariantId })
                .ToListAsync(cancellationToken))
            .Select(i => new SmartAlertProductPick(i.ProductId, i.VariantId))
            .ToList();
        var siteNames = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .ToDictionary(c => c.CompanyExtensionId, c => c.Name);
        var products = await SmartAlertProductPicks.DescribeAsync(productRepository, companyId, picks, siteNames, cancellationToken);
        var usage = await AutomationNamesAsync([group.Id], cancellationToken);

        return new SmartAlertProductGroupResponse(group.Id, group.Name, products, usage[group.Id].ToList());
    }

    /// <inheritdoc />
    public async Task<SmartAlertProductGroupSummaryResponse> SaveAsync(
        Guid userId, SaveSmartAlertProductGroupRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var group = request.Id is { } id ? await FindAsync(companyId, id, tracking: true) : null;

        var name = SmartAlertText.Clean(request.Name, SmartAlertColumnLengths.ProductGroupName) ?? throw SmartAlertErrors.ProductGroupNameRequired;
        var groupId = group?.Id ?? Guid.Empty;
        if (await groupRepository.GetWhere(g => g.CompanyId == companyId && g.Name == name && g.Id != groupId, tracking: false).AnyAsync(cancellationToken))
            throw SmartAlertErrors.ProductGroupNameTaken(name);
        if (group is null && await groupRepository.GetWhere(g => g.CompanyId == companyId, tracking: false).CountAsync(cancellationToken) >= MaxGroups)
            throw SmartAlertErrors.TooManyProductGroups(MaxGroups);

        if ((request.ProductIds?.Count ?? 0) + (request.VariantIds?.Count ?? 0) > MaxProducts)
            throw SmartAlertErrors.TooManyGroupProducts(MaxProducts);
        var picks = await SmartAlertProductPicks.ValidateAsync(productRepository, companyId, request.ProductIds, request.VariantIds, cancellationToken);
        if (picks.Count == 0)
            throw SmartAlertErrors.ProductGroupEmpty;

        var now = DateTime.UtcNow;
        if (group is null)
        {
            group = new SmartAlertProductGroup { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await groupRepository.AddAsync(group);
        }

        group.Name = name;
        group.UpdatedDate = now;
        await SaveItemsAsync(group.Id, picks, now, cancellationToken);
        await groupRepository.SaveChangesAsync();

        var usage = await AutomationNamesAsync([group.Id], cancellationToken);
        return Summary(group, picks.Count, usage);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, DeleteSmartAlertProductGroupRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var group = await FindAsync(companyId, request.Id, tracking: true);

        // Grubu kullanan otomasyon seçimsiz kalmasın; firma önce otomasyondan çıkarır. Gruptaki ürün satırları grupla birlikte
        // silinir (veritabanında ON DELETE CASCADE).
        var usedBy = (await AutomationNamesAsync([group.Id], cancellationToken))[group.Id].ToList();
        if (usedBy.Count > 0)
            throw SmartAlertErrors.ProductGroupInUse(string.Join(", ", usedBy));

        groupRepository.Remove(group);
        await groupRepository.SaveChangesAsync();
    }

    private async Task<SmartAlertProductGroup> FindAsync(Guid companyId, Guid id, bool tracking)
        => await groupRepository.GetSingleAsync(g => g.Id == id && g.CompanyId == companyId, tracking) ?? throw SmartAlertErrors.ProductGroupNotFound;

    private async Task<Dictionary<Guid, int>> CountProductsAsync(List<Guid> groupIds, CancellationToken cancellationToken)
        => groupIds.Count == 0
            ? []
            : await itemRepository.GetWhere(i => groupIds.Contains(i.GroupId), tracking: false)
                .GroupBy(i => i.GroupId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    /// <summary>Grupları kullanan otomasyonların adları, ada göre.</summary>
    private async Task<ILookup<Guid, string>> AutomationNamesAsync(List<Guid> groupIds, CancellationToken cancellationToken)
    {
        if (groupIds.Count == 0)
            return Enumerable.Empty<(Guid, string)>().ToLookup(x => x.Item1, x => x.Item2);

        var rows = await (
                from link in automationGroupRepository.GetWhere(l => groupIds.Contains(l.GroupId), tracking: false)
                join automation in automationRepository.GetAll(tracking: false) on link.AutomationId equals automation.Id
                orderby automation.Name
                select new { link.GroupId, automation.Name })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(r => r.GroupId, r => r.Name);
    }

    private async Task SaveItemsAsync(Guid groupId, List<SmartAlertProductPick> picks, DateTime now, CancellationToken cancellationToken)
    {
        var saved = await itemRepository.GetWhere(i => i.GroupId == groupId).ToListAsync(cancellationToken);
        var selected = picks.ToHashSet();
        itemRepository.RemoveRange(saved.Where(i => !selected.Contains(new SmartAlertProductPick(i.ProductId, i.VariantId))));
        selected.ExceptWith(saved.Select(i => new SmartAlertProductPick(i.ProductId, i.VariantId)));
        await itemRepository.AddRangeAsync(selected.Select(pick => new SmartAlertProductGroupItem
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            ProductId = pick.ProductId,
            VariantId = pick.VariantId,
            CreatedDate = now,
            UpdatedDate = now
        }));
    }

    private static SmartAlertProductGroupSummaryResponse Summary(SmartAlertProductGroup group, int productCount, ILookup<Guid, string> usage)
        => new(group.Id, group.Name, productCount, usage[group.Id].ToList(), group.UpdatedDate);
}
