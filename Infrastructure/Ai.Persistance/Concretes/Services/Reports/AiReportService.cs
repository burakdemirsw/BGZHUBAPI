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
    IMessageRepository messageRepository,
    IConversationService conversationService,
    IAiReportRunner reportRunner) : IAiReportService
{
    private const int NameMaxLength = 150;
    private const int DescriptionMaxLength = 500;
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <param name="Name">Raporun başlığı; düz listede null.</param>
    /// <param name="FixedRange">Tarifte yazılı tarih aralığı.</param>
    private sealed record MessageReport(string? Name, AiReportDefinition Definition, bool SupportsPeriod, AiReportDateRange? FixedRange);

    /// <inheritdoc />
    public async Task<AiReportDraftResponse> GetDraftAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var report = await FindMessageReportAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        return new AiReportDraftResponse(report.Name ?? string.Empty, report.Definition.Period, report.SupportsPeriod, report.FixedRange?.ToString());
    }

    /// <inheritdoc />
    public async Task<AiChatExportFile> ExportMessageAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var report = await FindMessageReportAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        var run = await reportRunner.RunForUserAsync(companyId, report.Definition, new AiReportRunOptions(), cancellationToken);
        return ToFile(run, report.Name ?? run.SourceTitles[0]);
    }

    /// <inheritdoc />
    public async Task<AiReportResponse> SaveAsync(Guid userId, SaveAiReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (name, description) = ValidateText(request.Name, request.Description);
        var companyId = await conversationService.GetAccessibleConversationCompanyIdAsync(userId, request.ConversationId);
        var source = await FindMessageReportAsync(companyId, request.ConversationId, request.MessageId, cancellationToken);
        var definition = source.Definition with { Period = ValidatePeriod(request.Period, source.SupportsPeriod, source.FixedRange is not null) };

        var now = DateTime.UtcNow;
        var report = new AiReport
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            CreatedUserId = userId,
            Name = name,
            Description = description,
            IsShared = request.IsShared,
            DefinitionJson = JsonSerializer.Serialize(definition),
            SupportsPeriod = source.SupportsPeriod,
            FixedRange = source.FixedRange?.ToString(),
            ConversationId = request.ConversationId,
            CreatedDate = now,
            UpdatedDate = now
        };

        await reportRepository.AddAsync(report);
        await reportRepository.SaveChangesAsync();
        return await GetReportAsync(userId, report.Id, cancellationToken);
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
        if (period is null && report is { SupportsPeriod: true, Schedule.IsActive: true })
            throw AppErrors.AiReportInvalidRequest("Rapor zamanlanmış: sabit tarih seçmeden önce zamanlamayı kapatın.");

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

    /// <summary>Yanıttaki özel rapor; yoksa yanıttaki liste, bütün kolonlarıyla rapor sayılır.</summary>
    private async Task<MessageReport> FindMessageReportAsync(Guid companyId, Guid conversationId, Guid messageId, CancellationToken cancellationToken)
    {
        var message = await messageRepository
            .GetWhere(item => item.Id == messageId && item.ConversationId == conversationId, tracking: false)
            .Select(item => new { item.RenderPayloadJson, item.CreatedDate })
            .FirstOrDefaultAsync(cancellationToken);

        var payload = string.IsNullOrWhiteSpace(message?.RenderPayloadJson)
            ? null
            : JsonSerializer.Deserialize<AiChatRenderPayload>(message.RenderPayloadJson);

        if (payload?.Report is { } report)
        {
            return new MessageReport(
                report.Title,
                report.Definition,
                await reportRunner.SupportsPeriodAsync(companyId, report.Definition, cancellationToken),
                await reportRunner.GetFixedRangeAsync(companyId, report.Definition, cancellationToken));
        }

        if (payload?.Export is not { } export)
            throw AppErrors.AiReportSourceNotFound;

        var definition = new AiReportDefinition { Sources = [new AiReportSource(export.ToolName, export.Arguments)] };
        var range = await reportRunner.GetFixedRangeAsync(companyId, definition, cancellationToken);
        // Dönem, yanıtın yazıldığı güne göre anlaşılır: dün sorulan "bugünkü siparişler" raporu her gün o günü okur.
        var period = range is null ? null : AiReportPeriods.Infer(range, DateOnly.FromDateTime(message!.CreatedDate.ToUniversalTime() + TurkeyOffset));
        return new MessageReport(null, definition with { Period = period }, await reportRunner.SupportsPeriodAsync(companyId, definition, cancellationToken), range);
    }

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
