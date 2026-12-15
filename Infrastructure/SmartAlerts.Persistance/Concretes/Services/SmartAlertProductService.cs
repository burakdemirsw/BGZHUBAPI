using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Reading;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertProductService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertProductRepository productRepository) : ISmartAlertProductService
{
    private const int MaxPageSize = 100;

    /// <summary>Aramada bakılan en fazla kelime; yapıştırılan uzun metin sorguyu büyütmesin.</summary>
    private const int MaxSearchWords = 8;

    /// <inheritdoc />
    public async Task<PagedResult<SmartAlertProductResponse>> GetPagedAsync(
        Guid userId, SmartAlertProductPagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var watchedIds = await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false)
            .Select(s => s.CompanyExtensionId)
            .ToListAsync(cancellationToken);
        var sites = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .Where(c => watchedIds.Contains(c.CompanyExtensionId))
            .ToDictionary(c => c.CompanyExtensionId, c => c.Name);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var words = (request.SearchTerm ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Take(MaxSearchWords)
            .ToList();
        var (items, totalCount) = await productRepository.GetPagedAsync(sites.Keys.ToList(), words, pageNumber, pageSize, cancellationToken);

        return PagedResult<SmartAlertProductResponse>.Create(
            items.Select(p => Map(p, sites.GetValueOrDefault(p.CompanyExtensionId))).ToList(), pageNumber, pageSize, totalCount);
    }

    internal static SmartAlertProductResponse Map(SmartAlertProductSummary product, string? sourceName)
        => new(product.Id, product.Name, product.StockCode, sourceName, product.StockQuantity, product.IsActive, product.IsRemoved);
}
