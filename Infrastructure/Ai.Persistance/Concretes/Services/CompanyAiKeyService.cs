#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.CompanyAiKey;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.Repositories;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class CompanyAiKeyService(
    ICompanyAiKeyRepository repository,
    ICompanyRepository companyRepository,
    IAiRequestLogRepository logRepository,
    IOpenAiAdminClient openAi,
    ICompanyAiKeyRouter router,
    CompanyAiKeyCipher cipher,
    ILogger<CompanyAiKeyService> logger) : ICompanyAiKeyService
{
    private const string ServiceAccountName = "BGZHUB";
    private const string OpenAiAddressPrefix = "https://api.openai.com/";
    private const int MaxProjectNameLength = 100;
    private const int KeyHintLength = 4;
    private const decimal MinLimitUsd = 1m;
    private const decimal MaxLimitUsd = 100_000m;

    /// <summary>Aynı anda iki istek OpenAI'da iki proje / anahtar açmasın (OpenAI'da proje silinemez).</summary>
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    /// <inheritdoc />
    public async Task<CompanyAiKeyResponse> GetAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await GetCompanyNameAsync(companyId, cancellationToken);
        return MapToResponse(await FindAsync(companyId, tracking: false, cancellationToken));
    }

    /// <inheritdoc />
    public Task<CompanyAiKeyResponse> CreateAsync(Guid companyId, CreateCompanyAiKeyRequest request, CancellationToken cancellationToken = default)
    {
        var limit = ValidateLimit(request?.MonthlyLimitUsd);
        return WriteAsync(async () =>
        {
            var companyName = await GetCompanyNameAsync(companyId, cancellationToken);
            var existing = await FindAsync(companyId, tracking: true, cancellationToken);
            if (existing?.EncryptedApiKey is not null)
                throw AppErrors.CompanyAiKeyAlreadyExists;

            var entity = await EnsureProjectAsync(existing, companyId, companyName, cancellationToken);

            // Limit anahtardan önce konur: anahtar hiç limitsiz çalışmaz. Eski projede kalan limit de istenene çekilir.
            if (limit is not null || existing is not null)
                await openAi.SetSpendLimitAsync(entity.OpenAiProjectId, limit, cancellationToken);

            await IssueKeyAsync(entity, cancellationToken);
            return MapToResponse(entity);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<CompanyAiKeyResponse> RenewAsync(Guid companyId, CancellationToken cancellationToken = default)
        => WriteAsync(async () =>
        {
            var entity = await GetWithKeyAsync(companyId, cancellationToken);
            var oldServiceAccountId = entity.ServiceAccountId;

            await IssueKeyAsync(entity, cancellationToken);

            // Yeni anahtar kayıtlı ve kullanımda; eskisi silinemezse işlem geri alınmaz, kullanıcıya söylenir
            var isOldKeyDeleted = await TryDeleteServiceAccountAsync(entity.OpenAiProjectId, oldServiceAccountId);
            return MapToResponse(entity, isOldKeyDeleted
                ? null
                : "Yeni anahtar kullanımda ama eski anahtar OpenAI'da silinemedi. OpenAI panelinden projenin eski servis hesabını silin.");
        }, cancellationToken);

    /// <inheritdoc />
    public Task<CompanyAiKeyResponse> SetEnabledAsync(Guid companyId, SetCompanyAiKeyEnabledRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return WriteAsync(async () =>
        {
            var entity = await GetWithKeyAsync(companyId, cancellationToken);
            entity.IsEnabled = request.IsEnabled;
            await SaveAsync(entity);
            return MapToResponse(entity);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<CompanyAiKeyResponse> DeleteAsync(Guid companyId, CancellationToken cancellationToken = default)
        => WriteAsync(async () =>
        {
            var entity = await GetWithKeyAsync(companyId, cancellationToken);

            // Önce OpenAI: silinemezse kayıt durur ve yeniden denenebilir, sahipsiz geçerli anahtar kalmaz
            if (entity.ServiceAccountId is { } serviceAccountId)
                await openAi.DeleteServiceAccountAsync(entity.OpenAiProjectId, serviceAccountId, cancellationToken);

            entity.ServiceAccountId = null;
            entity.EncryptedApiKey = null;
            entity.ApiKeyHint = null;
            entity.KeyCreatedDate = null;
            entity.LastRejectedDate = null;
            entity.IsEnabled = false;
            await SaveAsync(entity);
            return MapToResponse(entity);
        }, cancellationToken);

    /// <inheritdoc />
    public async Task<CompanyAiKeyUsageResponse> GetUsageAsync(Guid companyId, CancellationToken cancellationToken = default)
        => await BuildUsageAsync(await GetWithProjectAsync(companyId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<CompanyAiKeyUsageResponse> SetLimitAsync(Guid companyId, SetCompanyAiKeyLimitRequest request, CancellationToken cancellationToken = default)
    {
        var limit = ValidateLimit(request?.MonthlyLimitUsd);
        var entity = await GetWithProjectAsync(companyId, cancellationToken);
        await openAi.SetSpendLimitAsync(entity.OpenAiProjectId, limit, cancellationToken);
        return await BuildUsageAsync(entity, cancellationToken);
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

    /// <summary>
    /// Şirketin projesini döner; yoksa ya da OpenAI panelinden arşivlendiyse yenisini açar. Proje hemen kaydedilir:
    /// sonraki adım başarısız olursa yeniden denemede ikinci proje açılmaz.
    /// </summary>
    private async Task<CompanyAiKey> EnsureProjectAsync(CompanyAiKey? entity, Guid companyId, string companyName, CancellationToken cancellationToken)
    {
        if (entity is not null && await openAi.IsProjectActiveAsync(entity.OpenAiProjectId, cancellationToken))
            return entity;

        var project = await openAi.CreateProjectAsync(Truncate(companyName, MaxProjectNameLength), cancellationToken);
        logger.LogInformation("Şirkete OpenAI projesi açıldı. CompanyId={CompanyId}, ProjectId={ProjectId}", companyId, project.Id);

        if (entity is null)
        {
            entity = new CompanyAiKey { Id = Guid.NewGuid(), CompanyId = companyId };
            await repository.AddAsync(entity);
        }

        var now = DateTime.UtcNow;
        entity.OpenAiProjectId = project.Id;
        entity.ProjectName = project.Name;
        entity.CreatedDate = now;
        entity.UpdatedDate = now;
        await repository.SaveChangesAsync();
        return entity;
    }

    /// <summary>Projede yeni anahtar açar ve kullanıma alır. Kaydedilemezse açılan anahtar OpenAI'da silinir.</summary>
    private async Task IssueKeyAsync(CompanyAiKey entity, CancellationToken cancellationToken)
    {
        var key = await openAi.CreateServiceAccountKeyAsync(entity.OpenAiProjectId, ServiceAccountName, cancellationToken);
        try
        {
            entity.ServiceAccountId = key.ServiceAccountId;
            entity.EncryptedApiKey = cipher.Encrypt(entity.CompanyId, key.ApiKey);
            entity.ApiKeyHint = key.ApiKey[^Math.Min(KeyHintLength, key.ApiKey.Length)..];
            entity.KeyCreatedDate = DateTime.UtcNow;
            entity.LastRejectedDate = null;
            entity.IsEnabled = true;
            await SaveAsync(entity);
        }
        catch
        {
            await TryDeleteServiceAccountAsync(entity.OpenAiProjectId, key.ServiceAccountId);
            throw;
        }
    }

    /// <summary>İstek iptal edilse de tamamlanır: yarıda kalırsa OpenAI'da sahipsiz geçerli bir anahtar kalır.</summary>
    private async Task<bool> TryDeleteServiceAccountAsync(string projectId, string? serviceAccountId)
    {
        if (serviceAccountId is null)
            return true;

        try
        {
            await openAi.DeleteServiceAccountAsync(projectId, serviceAccountId, CancellationToken.None);
            return true;
        }
        catch (AppException ex)
        {
            logger.LogError(ex, "OpenAI servis hesabı silinemedi; panelden silinmeli. ProjectId={ProjectId}, ServiceAccountId={ServiceAccountId}",
                projectId, serviceAccountId);
            return false;
        }
    }

    private async Task<CompanyAiKeyUsageResponse> BuildUsageAsync(CompanyAiKey entity, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var from = entity.CreatedDate > monthStart ? DateTime.SpecifyKind(entity.CreatedDate, DateTimeKind.Utc) : monthStart;

        var openAiCost = await openAi.GetProjectCostAsync(entity.OpenAiProjectId, from, cancellationToken);
        var limit = await openAi.GetSpendLimitAsync(entity.OpenAiProjectId, cancellationToken);
        var recordedCost = await logRepository
            .GetWhere(l => l.CompanyId == entity.CompanyId && l.CreatedDate >= from && l.CostUsd != null
                && l.Endpoint != null && l.Endpoint.StartsWith(OpenAiAddressPrefix), tracking: false)
            .SumAsync(l => l.CostUsd ?? 0m, cancellationToken);

        return new CompanyAiKeyUsageResponse(from, openAiCost, recordedCost, limit?.MonthlyLimitUsd, limit?.IsEnforcing ?? false);
    }

    private async Task SaveAsync(CompanyAiKey entity)
    {
        entity.UpdatedDate = DateTime.UtcNow;
        await repository.SaveChangesAsync();
        router.Invalidate(entity.CompanyId);
    }

    private async Task<CompanyAiKey?> FindAsync(Guid companyId, bool tracking, CancellationToken cancellationToken)
        => await repository.GetWhere(k => k.CompanyId == companyId, tracking).FirstOrDefaultAsync(cancellationToken);

    private async Task<CompanyAiKey> GetWithProjectAsync(Guid companyId, CancellationToken cancellationToken)
        => await FindAsync(companyId, tracking: false, cancellationToken) ?? throw AppErrors.CompanyAiKeyNotFound;

    private async Task<CompanyAiKey> GetWithKeyAsync(Guid companyId, CancellationToken cancellationToken)
        => await FindAsync(companyId, tracking: true, cancellationToken) is { EncryptedApiKey: not null } entity
            ? entity
            : throw AppErrors.CompanyAiKeyNotFound;

    private async Task<string> GetCompanyNameAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var company = await companyRepository
            .GetWhere(c => c.Id == companyId, tracking: false)
            .Select(c => new { c.Name })
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.CompanyNotFound;

        return string.IsNullOrWhiteSpace(company.Name) ? ServiceAccountName : company.Name.Trim();
    }

    private static decimal? ValidateLimit(decimal? limit)
    {
        if (limit is not { } value)
            return null;
        if (value is < MinLimitUsd or > MaxLimitUsd || decimal.Round(value, 2) != value)
            throw AppErrors.CompanyAiKeyInvalidLimit;
        return value;
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    private CompanyAiKeyResponse MapToResponse(CompanyAiKey? entity, string? warning = null)
        => new(
            openAi.IsConfigured,
            entity is not null,
            entity?.EncryptedApiKey is not null,
            entity?.IsEnabled ?? false,
            entity?.ProjectName,
            entity?.ApiKeyHint,
            entity?.KeyCreatedDate,
            entity?.LastRejectedDate,
            warning);
}
