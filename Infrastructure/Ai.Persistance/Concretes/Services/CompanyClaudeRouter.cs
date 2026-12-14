#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CompanyClaudeRouter(
    ICompanyClaudeWorkspaceRepository repository,
    IMemoryCache cache,
    IOptions<AnthropicAdminOptions> adminOptions,
    IOptions<AiChatProcessingOptions> processingOptions,
    ILogger<CompanyClaudeRouter> logger) : ICompanyClaudeRouter
{
    private const string CacheKeyPrefix = "companyclaudeworkspace:";

    /// <summary>Reddedilen alan bu süre denenmez: her istek önce reddedilip sonra yeniden gönderilmesin.</summary>
    private static readonly TimeSpan RejectedDuration = TimeSpan.FromMinutes(5);

    /// <summary>Alanı olmayan şirket de önbelleklenir (Id boş).</summary>
    private sealed record CachedWorkspace(string? Id);

    /// <inheritdoc />
    public async Task<ClaudeRoute?> FindRouteAsync(Guid? companyId, CancellationToken cancellationToken = default)
    {
        var admin = adminOptions.Value;
        if (companyId is not { } id || id == Guid.Empty || string.IsNullOrWhiteSpace(admin.ApiKey))
            return null;

        return await GetWorkspaceIdAsync(id, cancellationToken) is { } workspaceId
            ? new ClaudeRoute(admin.ApiKey.Trim(), admin.BaseUrl, workspaceId)
            : null;
    }

    /// <inheritdoc />
    public async Task MarkRejectedAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Claude şirketin çalışma alanını kabul etmedi, istek ortak anahtarla gönderildi. CompanyId={CompanyId}", companyId);
        cache.Set(CacheKeyPrefix + companyId, new CachedWorkspace(null), RejectedDuration);

        try
        {
            var now = DateTime.UtcNow;
            await repository
                .GetWhere(w => w.CompanyId == companyId, tracking: false)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.LastRejectedDate, now), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Çalışma alanının reddedildiği kaydedilemedi. CompanyId={CompanyId}", companyId);
        }
    }

    /// <inheritdoc />
    public void Invalidate(Guid companyId) => cache.Remove(CacheKeyPrefix + companyId);

    /// <summary>Kayıt okunamazsa (ör. tablo yok) AI durmaz, ortak anahtar kullanılır.</summary>
    private async Task<string?> GetWorkspaceIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeyPrefix + companyId;
        if (cache.TryGetValue(cacheKey, out CachedWorkspace? cached) && cached is not null)
            return cached.Id;

        string? workspaceId = null;
        try
        {
            workspaceId = await repository
                .GetWhere(w => w.CompanyId == companyId && w.IsEnabled, tracking: false)
                .Select(w => w.WorkspaceId)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Şirketin Claude çalışma alanı okunamadı, ortak anahtar kullanılıyor. CompanyId={CompanyId}", companyId);
        }

        cache.Set(cacheKey, new CachedWorkspace(workspaceId), TimeSpan.FromSeconds(Math.Max(1, processingOptions.Value.ConfigCacheSeconds)));
        return workspaceId;
    }
}
