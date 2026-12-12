using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// Raporu kimin görüp değiştirebileceği. Kullanıcının göremediği rapor (başkasının paylaşmadığı, başka şirketin) bulunamadı
/// sayılır.
/// </summary>
internal sealed class AiReportAccess(IUserRepository userRepository, IAiReportRepository reportRepository)
{
    internal async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await userRepository
            .GetWhere(user => user.Id == userId, tracking: false)
            .Select(user => user.CompanyId)
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.AiReportNotFound;

    /// <summary>Kullanıcının kendi raporları ve şirketinde paylaşılanlar (salt okunur).</summary>
    internal async Task<IQueryable<AiReport>> GetVisibleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return reportRepository
            .GetWhere(report => report.CompanyId == companyId && (report.CreatedUserId == userId || report.IsShared), tracking: false)
            .Include(report => report.CreatedUser)
            .Include(report => report.Schedules);
    }

    internal async Task<AiReport> FindVisibleAsync(Guid userId, Guid reportId, CancellationToken cancellationToken)
        => await (await GetVisibleAsync(userId, cancellationToken)).FirstOrDefaultAsync(report => report.Id == reportId, cancellationToken)
            ?? throw AppErrors.AiReportNotFound;

    /// <summary>Yalnız kullanıcının kendi raporu; değişiklik için izlenir.</summary>
    internal async Task<AiReport> FindOwnAsync(Guid userId, Guid reportId, CancellationToken cancellationToken)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await reportRepository
            .GetWhere(report => report.Id == reportId && report.CompanyId == companyId && report.CreatedUserId == userId)
            .Include(report => report.CreatedUser)
            .Include(report => report.Schedules)
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.AiReportNotFound;
    }

    internal static AiReportDefinition ReadDefinition(AiReport report)
        => JsonSerializer.Deserialize<AiReportDefinition>(report.DefinitionJson) ?? throw AppErrors.AiReportNotFound;
}
