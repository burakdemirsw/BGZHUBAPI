using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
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
public sealed partial class StorefrontQuickReplyService(
    IStorefrontRepository<StorefrontQuickReply> quickReplyRepository,
    IStorefrontReferenceRepository referenceRepository) : IStorefrontQuickReplyService
{
    private const int MaxTitleLength = 100;
    private const int MaxShortCodeLength = 30;
    private const int MaxContentLength = 2000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    [GeneratedRegex("^[a-z0-9çğıöşü-]+$")]
    private static partial Regex ShortCodePattern();

    /// <inheritdoc />
    public async Task<List<StorefrontQuickReplyResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        return await quickReplyRepository
            .GetWhere(r => r.CompanyId == companyId, tracking: false)
            .OrderBy(r => r.Title)
            .Select(r => new StorefrontQuickReplyResponse(r.Id, r.Title, r.ShortCode, r.Content))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<StorefrontQuickReplyResponse> SaveAsync(Guid userId, SaveStorefrontQuickReplyRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var title = RequireText(request.Title, "Başlık", MaxTitleLength);
        // "/Kargo " → "kargo"; Türkçe küçük harf (İ → i, I → ı)
        var shortCode = RequireText(request.ShortCode?.Trim().TrimStart('/').ToLower(Turkish), "Kısayol", MaxShortCodeLength);
        if (!ShortCodePattern().IsMatch(shortCode))
            throw StorefrontErrors.QuickReplyInvalid("Kısayolda yalnız harf, rakam ve tire kullanılabilir.");
        var content = RequireText(request.Content, "Yanıt", MaxContentLength);
        if (await quickReplyRepository.GetWhere(r => r.CompanyId == companyId && r.ShortCode == shortCode && r.Id != request.Id, tracking: false).AnyAsync(cancellationToken))
            throw StorefrontErrors.QuickReplyShortCodeExists(shortCode);

        var now = DateTime.UtcNow;
        StorefrontQuickReply reply;
        if (request.Id is { } id)
        {
            reply = await FindAsync(companyId, id, cancellationToken);
        }
        else
        {
            reply = new StorefrontQuickReply { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await quickReplyRepository.AddAsync(reply);
        }

        reply.Title = title;
        reply.ShortCode = shortCode;
        reply.Content = content;
        reply.UpdatedDate = now;
        await quickReplyRepository.SaveChangesAsync();
        return new StorefrontQuickReplyResponse(reply.Id, reply.Title, reply.ShortCode, reply.Content);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, StorefrontConversationIdRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        quickReplyRepository.Remove(await FindAsync(companyId, request.Id, cancellationToken));
        await quickReplyRepository.SaveChangesAsync();
    }

    private static string RequireText(string? value, string field, int maxLength)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw StorefrontErrors.QuickReplyInvalid($"{field} boş olamaz.");
        if (text.Length > maxLength)
            throw StorefrontErrors.QuickReplyInvalid($"{field} en fazla {maxLength} karakter olabilir.");
        return text;
    }

    private async Task<StorefrontQuickReply> FindAsync(Guid companyId, Guid id, CancellationToken cancellationToken)
        => await quickReplyRepository.GetWhere(r => r.Id == id && r.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.QuickReplyNotFound;

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
}
