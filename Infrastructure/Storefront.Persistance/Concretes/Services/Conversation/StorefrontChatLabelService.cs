using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Conversation;

/// <inheritdoc />
public sealed class StorefrontChatLabelService(
    IStorefrontRepository<StorefrontChatLabel> labelRepository,
    IStorefrontReferenceRepository referenceRepository) : IStorefrontChatLabelService
{
    private const int MaxNameLength = 40;
    private const int MaxLabelCount = 50;

    /// <inheritdoc />
    public async Task<List<StorefrontChatLabelResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        return await labelRepository
            .GetWhere(l => l.CompanyId == companyId, tracking: false)
            .OrderBy(l => l.Name)
            .Select(l => new StorefrontChatLabelResponse(l.Id, l.Name, l.IsList))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontChatLabelResponse> SaveAsync(Guid userId, SaveStorefrontChatLabelRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > MaxNameLength)
            throw StorefrontErrors.ChatLabelNameInvalid(MaxNameLength);
        if (await labelRepository.GetWhere(l => l.CompanyId == companyId && l.Name == name && l.Id != request.Id, tracking: false).AnyAsync(cancellationToken))
            throw StorefrontErrors.ChatLabelExists(name);

        var now = DateTime.UtcNow;
        StorefrontChatLabel label;
        if (request.Id is { } id)
        {
            label = await FindAsync(companyId, id, cancellationToken);
        }
        else
        {
            if (await labelRepository.GetWhere(l => l.CompanyId == companyId, tracking: false).CountAsync(cancellationToken) >= MaxLabelCount)
                throw StorefrontErrors.ChatLabelLimitReached(MaxLabelCount);
            label = new StorefrontChatLabel { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await labelRepository.AddAsync(label);
        }

        label.Name = name;
        label.IsList = request.IsList;
        label.UpdatedDate = now;
        await labelRepository.SaveChangesAsync();
        return new StorefrontChatLabelResponse(label.Id, label.Name, label.IsList);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        // Sohbet eşleşmeleri veritabanında etiketle birlikte silinir (ON DELETE CASCADE)
        labelRepository.Remove(await FindAsync(companyId, request.Id, cancellationToken));
        await labelRepository.SaveChangesAsync();
    }

    private async Task<StorefrontChatLabel> FindAsync(Guid companyId, Guid id, CancellationToken cancellationToken)
        => await labelRepository.GetWhere(l => l.Id == id && l.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.ChatLabelNotFound;

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
}
