#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.CompanyClaudeWorkspace;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CompanyClaudeWorkspaceService(
    ICompanyClaudeWorkspaceRepository repository,
    ICompanyRepository companyRepository,
    IAiRequestLogRepository logRepository,
    IAnthropicAdminClient claude,
    ICompanyClaudeRouter router,
    ILogger<CompanyClaudeWorkspaceService> logger) : ICompanyClaudeWorkspaceService
{
    private const string DefaultWorkspaceName = "BGZHUB";
    private const string ClaudeAddressPrefix = "https://api.anthropic.com/";
    // Claude ad sınırını belgelemiyor; panelde okunur kalacak bir uzunluk
    private const int MaxWorkspaceNameLength = 40;

    /// <summary>Aynı anda iki istek Claude'da iki alan açmasın (alan silinemez, yalnız arşivlenir).</summary>
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    /// <inheritdoc />
    public async Task<CompanyClaudeWorkspaceResponse> GetAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await GetCompanyNameAsync(companyId, cancellationToken);
        return MapToResponse(await FindAsync(companyId, tracking: false, cancellationToken));
    }

    /// <inheritdoc />
    public Task<CompanyClaudeWorkspaceResponse> CreateAsync(Guid companyId, CancellationToken cancellationToken = default)
        => WriteAsync(async () =>
        {
            var companyName = await GetCompanyNameAsync(companyId, cancellationToken);
            var entity = await FindAsync(companyId, tracking: true, cancellationToken);
            if (entity is not null && await claude.IsWorkspaceActiveAsync(entity.WorkspaceId, cancellationToken))
                throw AppErrors.CompanyClaudeWorkspaceAlreadyExists;

            var workspace = await claude.CreateWorkspaceAsync(Truncate(companyName, MaxWorkspaceNameLength), cancellationToken);
            logger.LogInformation("Şirkete Claude çalışma alanı açıldı. CompanyId={CompanyId}, WorkspaceId={WorkspaceId}", companyId, workspace.Id);

            if (entity is null)
            {
                entity = new CompanyClaudeWorkspace { Id = Guid.NewGuid(), CompanyId = companyId };
                await repository.AddAsync(entity);
            }

            // Alan hemen kaydedilir: sonraki adım başarısız olursa yeniden denemede ikinci alan açılmaz
            entity.WorkspaceId = workspace.Id;
            entity.WorkspaceName = workspace.Name;
            entity.CreatedDate = DateTime.UtcNow;
            entity.LastRejectedDate = null;
            entity.IsEnabled = false;
            await SaveAsync(entity);

            if (!await CanSendAsync(entity, cancellationToken))
                return MapToResponse(entity,
                    "Çalışma alanı açıldı ama Claude bu alan adına isteği henüz kabul etmiyor; şirket ortak anahtarı kullanıyor. Birkaç dakika sonra Aktif yapmayı deneyin.");

            entity.IsEnabled = true;
            await SaveAsync(entity);
            return MapToResponse(entity);
        }, cancellationToken);

    /// <inheritdoc />
    public Task<CompanyClaudeWorkspaceResponse> SetEnabledAsync(Guid companyId, SetCompanyClaudeWorkspaceEnabledRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return WriteAsync(async () =>
        {
            var entity = await FindAsync(companyId, tracking: true, cancellationToken) ?? throw AppErrors.CompanyClaudeWorkspaceNotFound;
            if (request.IsEnabled)
            {
                if (!await claude.CanSendToWorkspaceAsync(entity.WorkspaceId, cancellationToken))
                    throw AppErrors.CompanyClaudeWorkspaceRejected;
                entity.LastRejectedDate = null;
            }

            entity.IsEnabled = request.IsEnabled;
            await SaveAsync(entity);
            return MapToResponse(entity);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CompanyClaudeWorkspaceUsageResponse> GetUsageAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var entity = await FindAsync(companyId, tracking: false, cancellationToken) ?? throw AppErrors.CompanyClaudeWorkspaceNotFound;
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var from = entity.CreatedDate > monthStart ? DateTime.SpecifyKind(entity.CreatedDate, DateTimeKind.Utc) : monthStart;

        var claudeCost = await claude.GetWorkspaceCostAsync(entity.WorkspaceId, from, cancellationToken);
        var recordedCost = await logRepository
            .GetWhere(l => l.CompanyId == companyId && l.CreatedDate >= from && l.CostUsd != null
                && l.Endpoint != null && l.Endpoint.StartsWith(ClaudeAddressPrefix), tracking: false)
            .SumAsync(l => l.CostUsd ?? 0m, cancellationToken);

        return new CompanyClaudeWorkspaceUsageResponse(from, claudeCost, recordedCost);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // YARDIMCILAR
    // ══════════════════════════════════════════════════════════════════════════════

    private static async Task<T> WriteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await WriteLock.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            WriteLock.Release();
        }
    }

    /// <summary>Alan açıldıktan sonra denetim başarısız olursa işlem hata sayılmaz: alan kayıtlıdır, sonradan açılabilir.</summary>
    private async Task<bool> CanSendAsync(CompanyClaudeWorkspace entity, CancellationToken cancellationToken)
    {
        try
        {
            return await claude.CanSendToWorkspaceAsync(entity.WorkspaceId, cancellationToken);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Yeni çalışma alanının erişimi denetlenemedi. WorkspaceId={WorkspaceId}", entity.WorkspaceId);
            return false;
        }
    }

    private async Task SaveAsync(CompanyClaudeWorkspace entity)
    {
        entity.UpdatedDate = DateTime.UtcNow;
        await repository.SaveChangesAsync();
        router.Invalidate(entity.CompanyId);
    }

    private async Task<CompanyClaudeWorkspace?> FindAsync(Guid companyId, bool tracking, CancellationToken cancellationToken)
        => await repository.GetWhere(w => w.CompanyId == companyId, tracking).FirstOrDefaultAsync(cancellationToken);

    private async Task<string> GetCompanyNameAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var company = await companyRepository
            .GetWhere(c => c.Id == companyId, tracking: false)
            .Select(c => new { c.Name })
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.CompanyNotFound;

        return string.IsNullOrWhiteSpace(company.Name) ? DefaultWorkspaceName : company.Name.Trim();
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength].TrimEnd();

    private CompanyClaudeWorkspaceResponse MapToResponse(CompanyClaudeWorkspace? entity, string? warning = null)
        => new(
            claude.IsConfigured,
            entity is not null,
            entity?.IsEnabled ?? false,
            entity?.WorkspaceName,
            entity?.CreatedDate,
            entity?.LastRejectedDate,
            warning);
}
