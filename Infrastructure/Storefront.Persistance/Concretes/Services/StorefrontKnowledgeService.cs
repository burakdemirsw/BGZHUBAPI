using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Knowledge;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontKnowledgeService(
    IStorefrontRepository<StorefrontKnowledgeEntry> knowledgeRepository,
    IStorefrontReferenceRepository referenceRepository) : IStorefrontKnowledgeService
{
    public const int MaxTitleLength = 150;
    public const int MaxContentLength = 4000;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontKnowledgeResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var entries = await knowledgeRepository
            .GetWhere(k => k.CompanyId == companyId, tracking: false)
            .OrderBy(k => k.SortOrder)
            .ThenBy(k => k.Title)
            .ToListAsync(cancellationToken);
        return entries.Select(ToResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<StorefrontKnowledgeResponse> SaveAsync(Guid userId, SaveStorefrontKnowledgeRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var title = request.Title?.Trim() ?? string.Empty;
        var content = request.Content?.Trim() ?? string.Empty;

        if (title.Length == 0)
            throw StorefrontErrors.KnowledgeTitleRequired;
        if (title.Length > MaxTitleLength)
            throw StorefrontErrors.KnowledgeTooLong("Başlık", MaxTitleLength);
        if (content.Length == 0)
            throw StorefrontErrors.KnowledgeContentRequired;
        if (content.Length > MaxContentLength)
            throw StorefrontErrors.KnowledgeTooLong("İçerik", MaxContentLength);

        var now = DateTime.UtcNow;
        StorefrontKnowledgeEntry entry;
        if (request.Id is { } id && id != Guid.Empty)
        {
            // Başka şirketin kaydı bulunamamış sayılır.
            entry = await knowledgeRepository
                .GetWhere(k => k.Id == id && k.CompanyId == companyId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw StorefrontErrors.KnowledgeNotFound;
        }
        else
        {
            entry = new StorefrontKnowledgeEntry
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedUserId = userId,
                CreatedDate = now,
            };
            await knowledgeRepository.AddAsync(entry);
        }

        entry.Title = title;
        entry.Content = content;
        entry.SortOrder = request.SortOrder;
        entry.IsActive = request.IsActive;
        entry.LastUpdatedUserId = userId;
        entry.UpdatedDate = now;

        await knowledgeRepository.SaveChangesAsync();
        return ToResponse(entry);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var entry = await knowledgeRepository
            .GetWhere(k => k.Id == id && k.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.KnowledgeNotFound;

        knowledgeRepository.Remove(entry);
        await knowledgeRepository.SaveChangesAsync();
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    private static StorefrontKnowledgeResponse ToResponse(StorefrontKnowledgeEntry k)
        => new(k.Id, k.Title, k.Content, k.SortOrder, k.IsActive, k.CreatedDate, k.UpdatedDate);
}
