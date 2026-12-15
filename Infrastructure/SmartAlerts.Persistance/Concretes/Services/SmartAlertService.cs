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
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Domain.Exceptions;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Evaluation;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Triggers;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    SmartAlertExpiry expiry) : ISmartAlertService
{
    private const int MaxPageSize = 100;

    /// <summary>Olayı artık tanımlı olmayan eski uyarıların simgesi.</summary>
    private const string DefaultIcon = "fa-solid fa-bell";

    /// <inheritdoc />
    public async Task<PagedResult<SmartAlertResponse>> GetPagedAsync(Guid userId, SmartAlertPagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        await expiry.ResolveExpiredAsync(companyId, cancellationToken);

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var query = Filter(alertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false), request);

        var totalCount = await query.CountAsync(cancellationToken);
        // Sürenler önce, kendi içinde yeniden eskiye.
        var alerts = await query
            .OrderBy(a => a.ResolvedDate != null || a.DismissedDate != null)
            .ThenByDescending(a => a.CreatedDate)
            .ThenBy(a => a.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var names = await GetNamesAsync(companyId, cancellationToken);
        return PagedResult<SmartAlertResponse>.Create(alerts.Select(a => Map(a, names)).ToList(), pageNumber, pageSize, totalCount);
    }

    /// <inheritdoc />
    public async Task<SmartAlertResponse> DismissAsync(Guid userId, DismissSmartAlertRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var alert = await alertRepository.GetSingleAsync(a => a.Id == request.Id && a.CompanyId == companyId) ?? throw SmartAlertErrors.AlertNotFound;
        if (alert.ResolvedDate is not null || alert.DismissedDate is not null)
            throw SmartAlertErrors.AlertNotOpen;

        var now = DateTime.UtcNow;
        alert.DismissedDate = now;
        alert.DismissedByUserId = userId;
        alert.UpdatedDate = now;
        await alertRepository.SaveChangesAsync();
        return Map(alert, await GetNamesAsync(companyId, cancellationToken));
    }

    private static IQueryable<SmartAlert> Filter(IQueryable<SmartAlert> query, SmartAlertPagedRequest request)
    {
        if (request.AutomationId is { } automationId)
            query = query.Where(a => a.AutomationId == automationId);

        query = request.Status?.Trim().ToLowerInvariant() switch
        {
            SmartAlertCodes.AlertStatuses.Open => query.Where(a => a.ResolvedDate == null && a.DismissedDate == null),
            SmartAlertCodes.AlertStatuses.Dismissed => query.Where(a => a.ResolvedDate == null && a.DismissedDate != null),
            SmartAlertCodes.AlertStatuses.Resolved => query.Where(a => a.ResolvedDate != null),
            _ => query
        };

        if (request.StartDate is { } startDate)
        {
            var from = SmartAlertTime.TurkeyToUtc(startDate.Date);
            query = query.Where(a => a.CreatedDate >= from);
        }

        if (request.EndDate is { } endDate)
        {
            var to = SmartAlertTime.TurkeyToUtc(endDate.Date.AddDays(1));
            query = query.Where(a => a.CreatedDate < to);
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(a => a.Title.Contains(term) || a.Detail.Contains(term));
        }

        return query;
    }

    private async Task<AlertNames> GetNamesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var sources = (await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken))
            .ToDictionary(c => c.CompanyExtensionId, c => c.Name);
        var automations = await automationRepository.GetWhere(a => a.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(a => a.Id, a => a.Name, cancellationToken);
        return new AlertNames(sources, automations);
    }

    private static SmartAlertResponse Map(SmartAlert alert, AlertNames names)
    {
        var definition = SmartAlertTriggerCatalog.Find(alert.RuleCode)?.Definition;
        return new SmartAlertResponse(
            alert.Id,
            alert.AutomationId,
            alert.AutomationId is { } automationId ? names.Automations.GetValueOrDefault(automationId) : null,
            alert.RuleCode,
            definition?.Name ?? alert.RuleCode,
            definition?.Icon ?? DefaultIcon,
            alert.Title,
            alert.Detail,
            alert.CompanyExtensionId is { } sourceId ? names.Sources.GetValueOrDefault(sourceId) : null,
            alert.LinkUrl,
            StatusOf(alert),
            alert.CreatedDate,
            alert.ResolvedDate,
            alert.DismissedDate);
    }

    private static string StatusOf(SmartAlert alert) => alert switch
    {
        { ResolvedDate: not null } => SmartAlertCodes.AlertStatuses.Resolved,
        { DismissedDate: not null } => SmartAlertCodes.AlertStatuses.Dismissed,
        _ => SmartAlertCodes.AlertStatuses.Open
    };

    private sealed record AlertNames(Dictionary<Guid, string> Sources, Dictionary<Guid, string> Automations);
}
