using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Repositories;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <inheritdoc cref="INebimCustomQueryService" />
public sealed class NebimCustomQueryService(
    INebimCustomQueryRepository queryRepository,
    IUserRepository userRepository,
    ILogger<NebimCustomQueryService> logger) : INebimCustomQueryService
{
    private const int MaxCatalogQueries = 100;
    private const int DescriptionMaxLength = 1000;
    private const int ParametersMaxLength = 1000;

    // ══════════════════════════════════════════════════════════════════════════════
    // SOHBET
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task RecordAsync(Guid companyId, Guid? userId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);

        if (!execution.Success)
            return;

        try
        {
            if (NebimCustomQueryTools.IsSave(execution.ToolName))
                await RecordSavedAsync(companyId, userId, execution, cancellationToken);
            else if (NebimCustomQueryTools.IsRun(execution.ToolName) && (execution.TotalCount ?? execution.RowCount) > 0)
                await RecordRunAsync(companyId, execution, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Nebim özel sorgusu kayda geçirilemedi. CompanyId={CompanyId}, Tool={ToolName}", companyId, execution.ToolName);
        }
    }

    /// <inheritdoc />
    public async Task<NebimCustomQueryCatalog> GetCatalogAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        // Cevap getirmemiş sorgu (yazılmış ama hata vermiş ya da boş dönmüş) önerilmez.
        var queries = await queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.IsActive && query.LastRunDate != null, tracking: false)
            .OrderByDescending(query => query.LastRunDate)
            .Take(MaxCatalogQueries + 1)
            .Select(query => new NebimCustomQueryCatalogItem(query.Name, query.Description, query.Parameters, query.ResultColumns))
            .ToListAsync(cancellationToken);

        // Talimat her soruda aynı sırayla kurulsun ki sağlayıcının prompt önbelleği bozulmasın.
        return new NebimCustomQueryCatalog(
            queries.Take(MaxCatalogQueries).OrderBy(query => query.Name, StringComparer.Ordinal).ToList(),
            queries.Count > MaxCatalogQueries);
    }

    /// <inheritdoc />
    public async Task<bool> IsClosedAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken = default)
    {
        string name;
        try
        {
            name = NebimCustomQueryReader.ReadQueryName(argumentsJson);
        }
        catch (JsonException)
        {
            // Bozuk argümanı aracın kendisi hata olarak modele bildirir.
            return false;
        }

        return await queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == name && !query.IsActive, tracking: false)
            .AnyAsync(cancellationToken);
    }

    private async Task RecordSavedAsync(Guid companyId, Guid? userId, NebimToolExecutionResponse execution, CancellationToken cancellationToken)
    {
        if (NebimCustomQueryReader.ReadSaved(execution) is not { } saved)
            return;

        var now = DateTime.Now;
        var description = Truncate(saved.Description, DescriptionMaxLength)!;
        var parameters = Truncate(saved.Parameters, ParametersMaxLength);

        // Aynı adla yeniden yazılan sorgu yeni bir sorgudur: açılır ve cevap getirene kadar önerilmez.
        var updatedCount = await queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == saved.Name)
            .ExecuteUpdateAsync(set => set
                .SetProperty(query => query.Description, description)
                .SetProperty(query => query.SqlText, saved.SqlText)
                .SetProperty(query => query.Parameters, parameters)
                .SetProperty(query => query.ResultColumns, saved.ResultColumns)
                .SetProperty(query => query.IsActive, true)
                .SetProperty(query => query.LastRunDate, (DateTime?)null)
                .SetProperty(query => query.UpdatedDate, now), cancellationToken);

        if (updatedCount > 0)
            return;

        var entity = new NebimCustomQuery
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            Name = saved.Name,
            Description = description,
            SqlText = saved.SqlText,
            Parameters = parameters,
            ResultColumns = saved.ResultColumns,
            IsActive = true,
            CreatedUserId = userId,
            CreatedDate = now,
            UpdatedDate = now
        };

        await queryRepository.AddAsync(entity);
        try
        {
            await queryRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Eklenemeyen kayıt context'ten ayrılır ki sohbetin sonraki kaydı onu tekrar yazmaya çalışmasın.
            queryRepository.Remove(entity);
            throw;
        }
    }

    private Task<int> RecordRunAsync(Guid companyId, NebimToolExecutionResponse execution, CancellationToken cancellationToken)
    {
        var name = NebimCustomQueryReader.ReadQueryName(execution.ArgumentsJson);
        var now = DateTime.Now;

        return queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == name)
            .ExecuteUpdateAsync(set => set.SetProperty(query => query.LastRunDate, now), cancellationToken);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // EKRAN
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<NebimCustomQueryResponse>> GetListAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);

        return await queryRepository
            .GetWhere(query => query.CompanyId == companyId, tracking: false)
            .OrderByDescending(query => query.CreatedDate)
            .Select(query => new NebimCustomQueryResponse(
                query.Id,
                query.Name,
                query.Description,
                query.Parameters,
                query.ResultColumns,
                query.IsActive,
                query.LastRunDate,
                userRepository.GetAll(false)
                    .Where(user => user.Id == query.CreatedUserId)
                    .Select(user => user.Name + " " + user.LastName)
                    .FirstOrDefault(),
                query.CreatedDate,
                query.UpdatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<NebimCustomQuerySqlResponse> GetSqlAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);

        return await queryRepository
            .GetWhere(query => query.Id == id && query.CompanyId == companyId, tracking: false)
            .Select(query => new NebimCustomQuerySqlResponse(query.Id, query.SqlText))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.NebimCustomQueryNotFound;
    }

    /// <inheritdoc />
    public async Task SetActiveAsync(Guid userId, Guid id, bool isActive, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var now = DateTime.Now;

        var updatedCount = await queryRepository
            .GetWhere(query => query.Id == id && query.CompanyId == companyId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(query => query.IsActive, isActive)
                .SetProperty(query => query.UpdatedDate, now), cancellationToken);

        if (updatedCount == 0)
            throw AppErrors.NebimCustomQueryNotFound;
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(user => user.Id == userId, tracking: false)
            .Select(user => user.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyAccessDenied;
    }

    private static string? Truncate(string? value, int maxLength)
        => value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
