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
    /// <summary>Sonucu iade olmayan talepler (dbo.WmsReturnClaimStatuses): reddedildi (5), iptal edildi (9).</summary>
    private static readonly List<byte> IgnoredClaimStatuses = [5, 9];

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

        // Kodlar veritabanında serbest yazılır ("İkas"); destek kontrolü normalize edilmiş kodla yapılır.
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

    /// <inheritdoc />
    public Task<bool> HasReturnClaimsAsync(Guid companyId, CancellationToken cancellationToken = default)
        => context.ReturnClaims.AsNoTracking().AnyAsync(c => c.CompanyId == companyId, cancellationToken);

    /// <inheritdoc />
    public async Task<List<SmartAlertReturnLine>> GetReturnLinesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default)
    {
        var rows = await (from c in context.ReturnClaims.AsNoTracking()
                          join l in context.ReturnClaimLines.AsNoTracking() on c.Id equals l.ClaimHeaderId
                          where c.CompanyId == companyId && c.ClaimDate >= since && !IgnoredClaimStatuses.Contains(c.StatusCode)
                                && l.Barcode != null && l.Barcode != "" && l.Quantity > 0
                          select new { l.Barcode, l.ItemDescription, l.Quantity, ReasonCode = l.ReturnReasonCode ?? c.ReturnReasonCode })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return [];

        var reasonNames = (await context.ReturnReasons.AsNoTracking()
                .Where(r => r.CompanyId == companyId)
                .Select(r => new { r.ReturnCode, r.ReturnReasonDescription })
                .ToListAsync(cancellationToken))
            .GroupBy(r => r.ReturnCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().ReturnReasonDescription, StringComparer.OrdinalIgnoreCase);

        return rows
            .Select(r => new SmartAlertReturnLine(
                r.Barcode!.Trim(),
                r.ItemDescription,
                r.Quantity,
                r.ReasonCode is null ? null : reasonNames.GetValueOrDefault(r.ReasonCode)))
            .ToList();
    }
}
