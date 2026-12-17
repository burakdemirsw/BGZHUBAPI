using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Lead;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.Lead;

/// <inheritdoc />
public sealed class StorefrontLeadPanelService(
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontRepository<StorefrontLead> leadRepository) : IStorefrontLeadPanelService
{
    private const int MaxPageSize = 100;

    private static readonly IReadOnlyDictionary<string, byte> StatusCodes = new Dictionary<string, byte>
    {
        [StorefrontLeadStatusNames.New] = StorefrontCodes.LeadStatuses.New,
        [StorefrontLeadStatusNames.Contacted] = StorefrontCodes.LeadStatuses.Contacted,
        [StorefrontLeadStatusNames.Won] = StorefrontCodes.LeadStatuses.Won,
        [StorefrontLeadStatusNames.Lost] = StorefrontCodes.LeadStatuses.Lost,
    };

    /// <inheritdoc />
    public async Task<StorefrontLeadListResponse> GetListAsync(
        Guid userId, StorefrontLeadListRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(1, request.Page);

        var searched = ApplySearch(
            ApplyPeriod(
                leadRepository.GetWhere(l => l.CompanyId == companyId, tracking: false),
                StorefrontPanelPeriod.Create(request.StartDate, request.EndDate)),
            StorefrontPanelSearch.Parse(request.Search));
        var counts = await searched
            .GroupBy(l => l.StatusCode)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

        var query = FindStatusCode(request.Status) is { } status ? searched.Where(l => l.StatusCode == status) : searched;
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(l => l.CreatedDate)
            .ThenBy(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new StorefrontLeadListResponse(
            await ToResponsesAsync(rows, cancellationToken),
            total,
            new StorefrontLeadCountsResponse(
                counts.Values.Sum(),
                counts.GetValueOrDefault(StorefrontCodes.LeadStatuses.New),
                counts.GetValueOrDefault(StorefrontCodes.LeadStatuses.Contacted),
                counts.GetValueOrDefault(StorefrontCodes.LeadStatuses.Won),
                counts.GetValueOrDefault(StorefrontCodes.LeadStatuses.Lost)));
    }

    /// <inheritdoc />
    public async Task<StorefrontLeadResponse> UpdateAsync(
        Guid userId, UpdateStorefrontLeadRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        var lead = await leadRepository
            .GetWhere(l => l.Id == request.Id && l.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.LeadNotFound;

        if (request.Status is not null)
            lead.StatusCode = FindStatusCode(request.Status) ?? throw StorefrontErrors.LeadStatusInvalid;
        if (request.Note is not null)
            lead.Note = ReadNote(request.Note);
        lead.UpdatedByUserId = userId;
        lead.UpdatedDate = DateTime.UtcNow;
        await leadRepository.SaveChangesAsync();

        return (await ToResponsesAsync([lead], cancellationToken))[0];
    }

    /// <summary>Not birden çok satır olabilir; satır sonları korunur.</summary>
    private static string? ReadNote(string value)
    {
        var note = value.Trim();
        return note.Length == 0 ? null
            : note.Length <= StorefrontLeadConfiguration.MaxNoteLength ? note
            : throw StorefrontErrors.FieldTooLong("Not", StorefrontLeadConfiguration.MaxNoteLength);
    }

    private async Task<List<StorefrontLeadResponse>> ToResponsesAsync(IReadOnlyList<StorefrontLead> leads, CancellationToken cancellationToken)
    {
        var userNames = await referenceRepository.GetUserNamesAsync(
            leads.Where(l => l.UpdatedByUserId != null).Select(l => l.UpdatedByUserId!.Value).Distinct().ToList(), cancellationToken);
        return leads.Select(l => new StorefrontLeadResponse(
                l.Id,
                l.SessionId,
                StatusCodes.First(s => s.Value == l.StatusCode).Key,
                l.FullName,
                StorefrontConversationRules.VisitorPhone(l.Phone),
                l.Email,
                l.Topic,
                l.Message,
                l.PreferredTime,
                l.Note,
                l.UpdatedByUserId is { } userId ? userNames.GetValueOrDefault(userId) : null,
                l.CreatedDate,
                l.UpdatedDate))
            .ToList();
    }

    private static byte? FindStatusCode(string? status)
        => status is not null && StatusCodes.TryGetValue(status.Trim().ToLowerInvariant(), out var code) ? code : null;

    private static IQueryable<StorefrontLead> ApplyPeriod(IQueryable<StorefrontLead> query, StorefrontPanelPeriod period)
    {
        if (period.From is { } from)
            query = query.Where(l => l.CreatedDate >= from);
        if (period.To is { } to)
            query = query.Where(l => l.CreatedDate < to);
        return query;
    }

    private static IQueryable<StorefrontLead> ApplySearch(IQueryable<StorefrontLead> query, StorefrontPanelSearch? search)
    {
        if (search is null)
            return query;

        var term = search.Term;
        var hasDigits = search.Digits is not null;
        var digits = search.Digits ?? string.Empty;
        return query.Where(l =>
            l.FullName.Contains(term)
            || (hasDigits && l.Phone.Contains(digits))
            || (l.Email != null && l.Email.Contains(term))
            || (l.Topic != null && l.Topic.Contains(term))
            || (l.Message != null && l.Message.Contains(term)));
    }

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw StorefrontErrors.CompanyNotResolved;
}
