using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Context;

namespace Storefront.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class StorefrontReferenceRepository(StorefrontDbContext context) : IStorefrontReferenceRepository
{
    /// <inheritdoc />
    public Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Dictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
            return [];

        var users = await context.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name, u.LastName })
            .ToListAsync(cancellationToken);

        return users.ToDictionary(u => u.Id, u => $"{u.Name} {u.LastName}".Trim());
    }

    /// <inheritdoc />
    public async Task<List<StorefrontAssigneeResponse>> GetAssigneesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var users = await context.Users.AsNoTracking()
            .Where(u => u.CompanyId == companyId && !u.IsBlocked)
            .OrderBy(u => u.Name).ThenBy(u => u.LastName)
            .Select(u => new { u.Id, u.Name, u.LastName })
            .ToListAsync(cancellationToken);

        return users.Select(u => new StorefrontAssigneeResponse(u.Id, $"{u.Name} {u.LastName}".Trim())).ToList();
    }

    /// <inheritdoc />
    public async Task<List<StorefrontSourceOptionResponse>> GetSourceExtensionsAsync(
        Guid companyId, IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default)
    {
        var rows = await (from ce in context.CompanyExtensions.AsNoTracking()
            join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
            where ce.CompanyId == companyId && d.IsActive && providerCodes.Contains(d.Code)
            orderby d.Name
            select new { ce.Id, d.Code, d.Name, ce.IsEnabled })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new StorefrontSourceOptionResponse(r.Id, ExtensionCodeNormalizer.Normalize(r.Code), r.Name, r.IsEnabled)).ToList();
    }

    /// <inheritdoc />
    public async Task<string?> GetExtensionCodeAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var code = await (from ce in context.CompanyExtensions.AsNoTracking()
            join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
            where ce.Id == companyExtensionId
            select d.Code)
            .FirstOrDefaultAsync(cancellationToken);

        return code is null ? null : ExtensionCodeNormalizer.Normalize(code);
    }

    /// <inheritdoc />
    public Task<StorefrontExtensionRef?> GetEnabledExtensionAsync(Guid companyExtensionId, CancellationToken cancellationToken = default)
        => (from ce in context.CompanyExtensions.AsNoTracking()
            join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
            where ce.Id == companyExtensionId && ce.IsEnabled && d.IsActive
            select new StorefrontExtensionRef(d.Id, d.Code))
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<StorefrontExtensionRef?> FindExtensionDefinitionAsync(string code, CancellationToken cancellationToken = default)
        => context.ExtensionDefinitions.AsNoTracking()
            .Where(d => d.Code == code && d.IsActive)
            .Select(d => new StorefrontExtensionRef(d.Id, d.Code))
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Dictionary<string, string>> GetExtensionPhotosAsync(
        IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default)
    {
        var rows = await context.ExtensionDefinitions.AsNoTracking()
            .Where(d => d.IsActive && providerCodes.Contains(d.Code) && d.PhotoUrl != null && d.PhotoUrl != "")
            .Select(d => new { d.Code, d.PhotoUrl })
            .ToListAsync(cancellationToken);

        var photos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
            photos.TryAdd(ExtensionCodeNormalizer.Normalize(row.Code), row.PhotoUrl!.Trim());
        return photos;
    }

    /// <inheritdoc />
    public async Task<List<StorefrontCatalogTarget>> GetCatalogTargetsAsync(
        IReadOnlyCollection<string> providerCodes, Guid? companyId = null, CancellationToken cancellationToken = default)
    {
        var rows = await (from w in context.Set<StorefrontWidget>().AsNoTracking()
                          join ce in context.CompanyExtensions.AsNoTracking() on w.CompanyExtensionId equals ce.Id
                          join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                          where w.IsActive && ce.IsEnabled && d.IsActive && providerCodes.Contains(d.Code)
                                && (companyId == null || w.CompanyId == companyId)
                          select new { w.CompanyId, CompanyExtensionId = ce.Id, d.Code })
            .Distinct()
            .ToListAsync(cancellationToken);

        // Sosyal Medya AI Asistanı'nın ürün sitesi de taranır: sitesinde sohbet olmayan şirket de ürün gösterebilsin.
        var socialRows = await (from s in context.Set<SocialAssistantSetting>().AsNoTracking()
                                join ce in context.CompanyExtensions.AsNoTracking() on s.CompanyExtensionId equals (Guid?)ce.Id
                                join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                                where ce.IsEnabled && d.IsActive && providerCodes.Contains(d.Code)
                                      && (companyId == null || s.CompanyId == companyId)
                                select new { s.CompanyId, CompanyExtensionId = ce.Id, d.Code })
            .Distinct()
            .ToListAsync(cancellationToken);
        rows = rows.Concat(socialRows).Distinct().ToList();

        return rows.Select(r => new StorefrontCatalogTarget(r.CompanyId, r.CompanyExtensionId, ExtensionCodeNormalizer.Normalize(r.Code))).ToList();
    }
}
