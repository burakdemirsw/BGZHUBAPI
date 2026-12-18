using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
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
public sealed partial class NebimCustomQueryService(
    INebimCustomQueryRepository queryRepository,
    IAiReportRepository reportRepository,
    IUserRepository userRepository,
    NebimQueryRunner queryRunner,
    ILogger<NebimCustomQueryService> logger) : INebimCustomQueryService
{
    /// <summary>Talimata giren kayıtlı sorgu sayısı (en son kullanılanlar); her ERP sorusunun maliyetine eklenir.</summary>
    private const int MaxCatalogQueries = 30;
    private const int DescriptionMinLength = 10;
    private const int DescriptionMaxLength = 1000;
    private const int ParametersMaxLength = 1000;
    private const int OrderByMaxLength = 200;

    /// <summary>Kaydetmeden önce bakılan diğer kayıtlar.</summary>
    private sealed record ExistingQuery(string Name, string Description, string? Parameters, string? ResultColumns, bool IsActive);

    // ══════════════════════════════════════════════════════════════════════════════
    // SOHBET
    // ══════════════════════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<NebimCustomQuerySaveResult> SaveAsync(Guid companyId, Guid? userId, SaveNebimCustomQueryRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = NebimCustomQueryTools.NormalizeName(request.Name);
        var description = request.Description?.Trim() ?? string.Empty;
        var sqlText = request.SqlText?.Trim() ?? string.Empty;
        var orderBy = request.OrderBy?.Trim() ?? string.Empty;

        var existingQueries = await queryRepository
            .GetWhere(query => query.CompanyId == companyId, tracking: false)
            .OrderBy(query => query.Name)
            .Select(query => new ExistingQuery(query.Name, query.Description, query.Parameters, query.ResultColumns, query.IsActive))
            .ToListAsync(cancellationToken);

        if (FindRequestError(name, description, sqlText, orderBy, existingQueries.Find(query => query.Name == name), request.Replace) is { } requestError)
            return NotSaved(requestError);

        var parameterNames = NebimQueryParameters.FindNames(sqlText);
        var check = await queryRunner.CheckAsync(companyId, NebimCustomQueryTools.Save, sqlText, parameterNames, orderBy, cancellationToken);
        if (check.Error is not null)
            return NotSaved(check.Error);

        if (!request.Replace && !request.SaveAsNew)
        {
            var similarQueries = existingQueries
                .Where(query => query.IsActive && NebimCustomQuerySimilarity.IsSimilar(query.ResultColumns, check.ResultColumns))
                .Select(query => new NebimCustomQueryCatalogItem(query.Name, query.Description, query.Parameters, query.ResultColumns))
                .ToList();
            if (similarQueries.Count > 0)
                return new NebimCustomQuerySaveResult(null, "Aynı bilgileri gösteren kayıtlı sorgu var.", similarQueries);
        }

        var saved = new NebimCustomQueryText(
            name, Truncate(description, DescriptionMaxLength)!, sqlText, Truncate(NebimQueryParameters.Join(parameterNames), ParametersMaxLength), check.ResultColumns, orderBy);
        await WriteAsync(companyId, userId, saved, cancellationToken);
        return new NebimCustomQuerySaveResult(saved, null, []);
    }

    /// <inheritdoc />
    public async Task RecordRunAsync(Guid companyId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);

        if (!execution.Success || !NebimCustomQueryTools.IsRun(execution.ToolName) || (execution.TotalCount ?? execution.RowCount) is null or 0)
            return;

        try
        {
            var name = NebimCustomQueryReader.ReadQueryName(execution.ArgumentsJson);
            var now = DateTime.Now;

            await queryRepository
                .GetWhere(query => query.CompanyId == companyId && query.Name == name)
                .ExecuteUpdateAsync(set => set.SetProperty(query => query.LastRunDate, now), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Nebim özel sorgusunun çalışma zamanı yazılamadı. CompanyId={CompanyId}", companyId);
        }
    }

    /// <inheritdoc />
    public async Task<string?> GetDisplayNameAsync(Guid companyId, NebimToolExecutionResponse execution, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);

        var isRunOnce = NebimCustomQueryTools.IsRunOnce(execution.ToolName);
        if (!execution.Success || (!isRunOnce && !NebimCustomQueryTools.IsRun(execution.ToolName)))
            return null;

        try
        {
            var description = isRunOnce
                ? NebimCustomQueryReader.ReadText(NebimCustomQueryReader.ReadFirstRow(execution.ArgumentsJson), "Title")
                : await ReadDescriptionAsync(companyId, NebimCustomQueryReader.ReadQueryName(execution.ArgumentsJson), cancellationToken);

            return string.IsNullOrWhiteSpace(description) ? null : NebimCustomQueryReader.ToDisplayName(description);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Nebim özel sorgusunun görünen adı okunamadı. CompanyId={CompanyId}", companyId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<NebimCustomQueryCatalog> GetCatalogAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        // Eski kayıtlardan hiç sonuç getirmemiş olan (yazılmış ama hata vermiş) önerilmez.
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

    /// <inheritdoc />
    public async Task<NebimCustomQueryText?> FindTextAsync(Guid companyId, string? name, CancellationToken cancellationToken = default)
    {
        var queryName = NebimCustomQueryTools.NormalizeName(name);

        return await queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == queryName, tracking: false)
            .Select(query => new NebimCustomQueryText(query.Name, query.Description, query.SqlText, query.Parameters, query.ResultColumns, query.OrderBy))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private Task<string?> ReadDescriptionAsync(Guid companyId, string name, CancellationToken cancellationToken)
        => queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == name, tracking: false)
            .Select(query => query.Description)
            .FirstOrDefaultAsync(cancellationToken)!;

    private static NebimCustomQuerySaveResult NotSaved(string reason) => new(null, reason, []);

    /// <param name="sameName">Bu addaki kayıt; yoksa <c>null</c>.</param>
    private static string? FindRequestError(string name, string description, string sqlText, string orderBy, ExistingQuery? sameName, bool replace)
    {
        if (sqlText.Length == 0)
            return "Kaydedilecek sorgu metni yok.";
        if (!NamePattern().IsMatch(name))
            return "Name 3-60 karakter olmalı, harfle başlamalı; yalnız küçük İngilizce harf, rakam ve _ kullanılabilir.";
        if (description.Length < DescriptionMinLength)
            return $"Description zorunludur: sorgunun ne gösterdiği en az {DescriptionMinLength} karakterle yazılmalı.";
        if (orderBy.Length > OrderByMaxLength)
            return "OrderBy tek bir sonuç kolonunun adı olmalı (isteğe bağlı DESC).";
        if (replace && sameName is null)
            return $"Güncellenecek kayıt bulunamadı: {name}. Adı KAYITLI SORGULAR listesinden al ya da yeni kayıt için Replace gönderme.";
        if (!replace && sameName is not null)
            return $"Bu adda kayıtlı sorgu var ({sameName.Description}). Kullanıcı onu güncellemek istiyorsa Replace = true gönder, yeni kayıt istiyorsa başka ad ver.";

        return null;
    }

    /// <summary>Aynı adda kayıt varsa günceller ve açar, yoksa ekler. Kullanıcı sonucu görüp kaydettirdiği için sorgu hemen önerilir.</summary>
    private async Task WriteAsync(Guid companyId, Guid? userId, NebimCustomQueryText saved, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var updatedCount = await queryRepository
            .GetWhere(query => query.CompanyId == companyId && query.Name == saved.Name)
            .ExecuteUpdateAsync(set => set
                .SetProperty(query => query.Description, saved.Description)
                .SetProperty(query => query.SqlText, saved.SqlText)
                .SetProperty(query => query.Parameters, saved.Parameters)
                .SetProperty(query => query.ResultColumns, saved.ResultColumns)
                .SetProperty(query => query.OrderBy, saved.OrderBy)
                .SetProperty(query => query.IsActive, true)
                .SetProperty(query => query.LastRunDate, now)
                .SetProperty(query => query.UpdatedDate, now), cancellationToken);

        if (updatedCount > 0)
            return;

        var entity = new NebimCustomQuery
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            Name = saved.Name,
            Description = saved.Description,
            SqlText = saved.SqlText,
            Parameters = saved.Parameters,
            ResultColumns = saved.ResultColumns,
            OrderBy = saved.OrderBy,
            IsActive = true,
            LastRunDate = now,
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

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var query = queryRepository.GetWhere(item => item.Id == id && item.CompanyId == companyId, tracking: false);

        var name = await query.Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.NebimCustomQueryNotFound;

        var reportCount = await CountReportsAsync(companyId, name, cancellationToken);
        if (reportCount > 0)
            throw AppErrors.NebimCustomQueryInUse(reportCount);

        await query.ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Sorguyu adıyla okuyan kayıtlı özel raporların sayısı.</summary>
    private async Task<int> CountReportsAsync(Guid companyId, string name, CancellationToken cancellationToken)
    {
        var definitions = await reportRepository
            .GetWhere(report => report.CompanyId == companyId && report.DefinitionJson.Contains(NebimCustomQueryTools.Run), tracking: false)
            .Select(report => report.DefinitionJson)
            .ToListAsync(cancellationToken);

        return definitions.Count(definition => (JsonSerializer.Deserialize<AiReportDefinition>(definition)?.Sources ?? [])
            .Where(source => NebimCustomQueryTools.IsRun(source.ToolName))
            .SelectMany(source => source.Arguments)
            .Any(arguments => NebimCustomQueryReader.ReadQueryName(arguments) == name));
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

    [GeneratedRegex("^[a-z][a-z0-9_]{2,59}$")]
    private static partial Regex NamePattern();
}
