using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Persistance.Context;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class InboxReferenceRepository(InboxDbContext context) : IInboxReferenceRepository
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
    public async Task<List<InboxAssigneeResponse>> GetAssigneesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var users = await context.Users.AsNoTracking()
            .Where(u => u.CompanyId == companyId && !u.IsBlocked)
            .OrderBy(u => u.Name).ThenBy(u => u.LastName)
            .Select(u => new { u.Id, u.Name, u.LastName })
            .ToListAsync(cancellationToken);
        return users.Select(u => new InboxAssigneeResponse(u.Id, $"{u.Name} {u.LastName}".Trim())).ToList();
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, InboxPlatformResponse>> GetPlatformsAsync(IReadOnlyCollection<Guid> companyExtensionIds, CancellationToken cancellationToken = default)
    {
        if (companyExtensionIds.Count == 0)
            return [];

        var rows = await context.CompanyExtensions.AsNoTracking()
            .Where(ce => companyExtensionIds.Contains(ce.Id))
            .Join(context.ExtensionDefinitions, ce => ce.ExtensionId, e => e.Id, (ce, e) => new { ce.Id, e.Code, e.Name, e.PhotoUrl })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Id, r => new InboxPlatformResponse(r.Code.ToLowerInvariant(), r.Name, r.PhotoUrl));
    }
}
