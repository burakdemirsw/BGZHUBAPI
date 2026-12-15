using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services;
using Extension.Application.Services.ConnectionTest;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Persistance.Context;

namespace SmartAlerts.Persistance.Concretes.Repositories;

/// <inheritdoc />
public class SmartAlertReferenceRepository(SmartAlertsDbContext context) : ISmartAlertReferenceRepository
{
    /// <inheritdoc />
    public Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<List<SmartAlertChannel>> GetChannelsAsync(
        Guid companyId, IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default)
    {
        var rows = await (from ce in context.CompanyExtensions.AsNoTracking()
                          join d in context.ExtensionDefinitions.AsNoTracking() on ce.ExtensionId equals d.Id
                          where ce.CompanyId == companyId && ce.IsEnabled && d.IsActive
                          orderby ce.Priority, d.Name
                          select new { ce.Id, d.Code, d.Name, ce.IsConnectionTestPassed, ce.IsLegacyConnection })
            .ToListAsync(cancellationToken);

        // Kodlar veritabanında serbest yazılır ("Ticimax"); destek kontrolü normalize edilmiş kodla yapılır.
        return rows
            .Select(r => new SmartAlertChannel(
                r.Id,
                companyId,
                ExtensionCodeNormalizer.Normalize(r.Code),
                r.Name,
                ExtensionConnectionReadiness.IsReady(r.Code, r.IsConnectionTestPassed, r.IsLegacyConnection)))
            .Where(c => providerCodes.Contains(c.ProviderCode))
            .ToList();
    }
}
