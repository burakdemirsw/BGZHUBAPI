using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
internal sealed class AiReportService(
    AiReportAccess access,
    IAiReportRepository reportRepository,
    AiReportMessageReader messageReader,
    IConversationService conversationService,
    IAiReportRunner reportRunner) : IAiReportService
{
    private const int NameMaxLength = 150;
    private const int DescriptionMaxLength = 500;

    /// <inheritdoc />
    public async Task<AiReportDraftResponse> GetDraftAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var report = await messageReader.FindAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        return new AiReportDraftResponse(report.Name ?? string.Empty, report.Definition.Period, report.SupportsPeriod, report.FixedRange?.ToString());
    }

    /// <inheritdoc />
    public async Task<AiChatExportFile> ExportMessageAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var report = await messageReader.FindAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        var run = await reportRunner.RunForUserAsync(companyId, report.Definition, new AiReportRunOptions(), cancellationToken);
        return ToFile(run, report.Name ?? run.SourceTitles[0]);
    }

    /// <inheritdoc />
    public async Task<AiReportResponse> SaveAsync(Guid userId, SaveAiReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (name, description) = ValidateText(request.Name, request.Description);
        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var source = await messageReader.FindAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        var definition = source.Definition with { Period = ValidatePeriod(request.Period, source.SupportsPeriod, source.FixedRange is not null) };

        return await AddAsync(new AiReport
        {
            CompanyId = companyId,
            CreatedUserId = userId,
            Name = name,
            Description = description,
            IsShared = request.IsShared,
            DefinitionJson = JsonSerializer.Serialize(definition),
            SupportsPeriod = source.SupportsPeriod,
            FixedRange = source.FixedRange?.ToString(),
            ConversationId = request.ConversationId
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AiReportResponse> SaveFromChatAsync(Guid userId, Guid conversationId, string name, AiReportDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);
        var supportsPeriod = await reportRunner.SupportsPeriodAsync(companyId, definition, cancellationToken);
        var fixedRange = await reportRunner.GetFixedRangeAsync(companyId, definition, cancellationToken);

        return await AddAsync(new AiReport
        {
            CompanyId = companyId,
            CreatedUserId = userId,
            Name = ValidateText(name, description: null).Name,
            DefinitionJson = JsonSerializer.Serialize(definition with { Period = ValidatePeriod(definition.Period, supportsPeriod, fixedRange is not null) }),
            SupportsPeriod = supportsPeriod,
            FixedRange = fixedRange?.ToString(),
            ConversationId = conversationId
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AiReportShortcutSaveResult> SaveShortcutAsync(
        Guid userId, Guid conversationId, string command, string name, AiReportDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var normalized = AiReportCommands.Normalize(command) ?? throw AppErrors.AiReportInvalidRequest(AiReportCommands.Rule);
        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);
        var supportsPeriod = await reportRunner.SupportsPeriodAsync(companyId, definition, cancellationToken);
        var fixedRange = await reportRunner.GetFixedRangeAsync(companyId, definition, cancellationToken);
        var definitionJson = JsonSerializer.Serialize(definition with { Period = ValidatePeriod(definition.Period, supportsPeriod, fixedRange is not null) });
        var validName = ValidateText(name, description: null).Name;

        var existing = await reportRepository
            .GetWhere(report => report.CompanyId == companyId && report.CreatedUserId == userId && report.Command == normalized)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            existing.Name = validName;
            existing.DefinitionJson = definitionJson;
            existing.SupportsPeriod = supportsPeriod;
            existing.FixedRange = fixedRange?.ToString();
            existing.ConversationId = conversationId;
            existing.UpdatedDate = DateTime.UtcNow;
            await reportRepository.SaveChangesAsync();
            return new AiReportShortcutSaveResult(existing.Id, IsUpdated: true);
        }

        var saved = await AddAsync(new AiReport
        {
            CompanyId = companyId,
            CreatedUserId = userId,
            Name = validName,
            DefinitionJson = definitionJson,
            SupportsPeriod = supportsPeriod,
            FixedRange = fixedRange?.ToString(),
            ConversationId = conversationId,
            Command = normalized
        }, cancellationToken);
        return new AiReportShortcutSaveResult(saved.Id, IsUpdated: false);
    }

    /// <inheritdoc />
    public async Task<List<AiReportShortcutResponse>> GetShortcutsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var reports = await (await access.GetVisibleAsync(userId, cancellationToken))
            .Where(report => report.Command != null)
            .ToListAsync(cancellationToken);

        return [.. AiReportShortcuts.SelectByCommand(reports, userId)
            .OrderBy(report => report.Command, StringComparer.Ordinal)
            .Select(report => new AiReportShortcutResponse(
                report.Id, report.Command!, report.Name, report.Description, report.CreatedUserId == userId, AiReportMapper.FullName(report.CreatedUser)))];
    }

    /// <inheritdoc />
    public async Task<AiReportResponse> SetCommandAsync(Guid userId, Guid reportId, SetAiReportCommandRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var report = await access.FindOwnAsync(userId, reportId, cancellationToken);
        var command = string.IsNullOrWhiteSpace(request.Command)
            ? null
            : AiReportCommands.Normalize(request.Command) ?? throw AppErrors.AiReportInvalidRequest(AiReportCommands.Rule);

        if (command is not null && await reportRepository
                .GetWhere(other => other.CompanyId == report.CompanyId && other.CreatedUserId == userId && other.Command == command && other.Id != report.Id, tracking: false)
                .AnyAsync(cancellationToken))
            throw AppErrors.AiReportInvalidRequest($"/{command} kısayolu başka bir raporunuzda kullanılıyor; farklı bir ad yazın.");

        report.Command = command;
        report.UpdatedDate = DateTime.UtcNow;
        await reportRepository.SaveChangesAsync();
        return AiReportMapper.ToResponse(report, userId);
    }

    /// <inheritdoc />
    public async Task<List<AiReportResponse>> GetReportsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var reports = await (await access.GetVisibleAsync(userId, cancellationToken))
            .OrderByDescending(report => report.UpdatedDate)
            .ToListAsync(cancellationToken);

        return reports.ConvertAll(report => AiReportMapper.ToResponse(report, userId));
    }

    /// <inheritdoc />
    public async Task<AiReportResponse> GetReportAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default)
        => AiReportMapper.ToResponse(await access.FindVisibleAsync(userId, reportId, cancellationToken), userId);

    /// <inheritdoc />
    public async Task<AiReportResponse> UpdateAsync(Guid userId, Guid reportId, UpdateAiReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (name, description) = ValidateText(request.Name, request.Description);
        var report = await access.FindOwnAsync(userId, reportId, cancellationToken);
        var period = ValidatePeriod(request.Period, report.SupportsPeriod, report.FixedRange is not null);
        if (period is null && report.SupportsPeriod && report.Schedules.Any(schedule => schedule.IsActive && AiReportScheduleTiming.IsRepeating(schedule.Frequency)))
            throw AppErrors.AiReportInvalidRequest("Rapor düzenli gönderiliyor: sabit tarih seçmeden önce zamanlamayı kapatın.");

        report.Name = name;
        report.Description = description;
        report.IsShared = request.IsShared;
        report.DefinitionJson = JsonSerializer.Serialize(AiReportAccess.ReadDefinition(report) with { Period = period });
        report.UpdatedDate = DateTime.UtcNow;

        await reportRepository.SaveChangesAsync();
        return AiReportMapper.ToResponse(report, userId);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default)
    {
        reportRepository.Remove(await access.FindOwnAsync(userId, reportId, cancellationToken));
        await reportRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<AiReportResultResponse> RunAsync(Guid userId, Guid reportId, RunAiReportRequest request, CancellationToken cancellationToken = default)
    {
        var (report, definition, run) = await RunSavedAsync(userId, reportId, request, cancellationToken);

        await reportRepository.RecordRunAsync(report.Id, run.Table.Sheet.Rows.Count, cancellationToken);
        return AiReportMapper.ToResponse(run, definition);
    }

    /// <inheritdoc />
    public async Task<AiChatExportFile> ExportAsync(Guid userId, Guid reportId, RunAiReportRequest request, CancellationToken cancellationToken = default)
    {
        var (report, _, run) = await RunSavedAsync(userId, reportId, request, cancellationToken);
        return ToFile(run, report.Name);
    }

    private async Task<AiReportResponse> AddAsync(AiReport report, CancellationToken cancellationToken)
    {
        report.Id = Guid.NewGuid();
        report.CreatedDate = report.UpdatedDate = DateTime.UtcNow;

        await reportRepository.AddAsync(report);
        await reportRepository.SaveChangesAsync();
        return await GetReportAsync(report.CreatedUserId, report.Id, cancellationToken);
    }

    private async Task<(AiReport Report, AiReportDefinition Definition, AiReportRun Run)> RunSavedAsync(Guid userId, Guid reportId, RunAiReportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var report = await access.FindVisibleAsync(userId, reportId, cancellationToken);
        var definition = AiReportAccess.ReadDefinition(report);
        var options = new AiReportRunOptions(AiReportPeriodGuard.ValidateOverride(request.Period, report.SupportsPeriod), Refresh: request.Refresh);
        return (report, definition, await reportRunner.RunForUserAsync(report.CompanyId, definition, options, cancellationToken));
    }

    private static AiChatExportFile ToFile(AiReportRun run, string title)
        => run.Table.Sheet.Rows.Count == 0 ? throw AppErrors.AiReportEmpty : AiReportMapper.ToFile(run, title);

    private static (string Name, string? Description) ValidateText(string? name, string? description)
    {
        var trimmedName = AiReportText.ToSingleLine(name);
        var trimmedDescription = description?.Trim();
        if (string.IsNullOrEmpty(trimmedName))
            throw AppErrors.AiReportInvalidRequest("Raporun adını yazın.");
        if (trimmedName.Length > NameMaxLength)
            throw AppErrors.AiReportInvalidRequest($"Rapor adı en fazla {NameMaxLength} karakter olabilir.");
        if (trimmedDescription?.Length > DescriptionMaxLength)
            throw AppErrors.AiReportInvalidRequest($"Açıklama en fazla {DescriptionMaxLength} karakter olabilir.");

        return (trimmedName, string.IsNullOrEmpty(trimmedDescription) ? null : trimmedDescription);
    }

    /// <summary>Boş dönem yalnız tarifte sabit tarih varsa geçerlidir; tarih almayan kaynakta dönem yok sayılır.</summary>
    private static string? ValidatePeriod(string? period, bool supportsPeriod, bool hasFixedRange)
    {
        var valid = AiReportPeriodGuard.ValidateOverride(period, supportsPeriod);
        return valid is null && supportsPeriod && !hasFixedRange
            ? throw AppErrors.AiReportInvalidRequest("Raporun dönemini seçin.")
            : valid;
    }
}
