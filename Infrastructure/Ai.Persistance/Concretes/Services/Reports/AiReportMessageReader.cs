using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Report;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Sohbet yanıtındaki rapor ya da liste.</summary>
/// <param name="Name">Raporun başlığı; düz listede null.</param>
/// <param name="FixedRange">Tarifte yazılı tarih aralığı.</param>
/// <param name="SavedReportId">Yanıtta kayıtlı bir rapor açıldıysa onun kaydı.</param>
internal sealed record AiMessageReport(
    string? Name,
    AiReportDefinition Definition,
    bool SupportsPeriod,
    AiReportDateRange? FixedRange,
    Guid? SavedReportId);

/// <summary>
/// Sohbet yanıtındaki raporun tarifini yanıtın kaydından okur; yanıtta rapor yoksa liste, bütün kolonlarıyla rapor sayılır.
/// Konuşmanın şirkete ait olduğunu çağıran denetler.
/// </summary>
internal sealed class AiReportMessageReader(IMessageRepository messageRepository, IAiReportRunner reportRunner)
{
    private const int MaxSearchedMessages = 20;
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <exception cref="AppException">Yanıtta rapor ya da liste yok.</exception>
    internal async Task<AiMessageReport> FindAsync(Guid companyId, Guid conversationId, Guid messageId, CancellationToken cancellationToken)
    {
        var message = await messageRepository
            .GetWhere(item => item.Id == messageId && item.ConversationId == conversationId, tracking: false)
            .Select(item => new { item.RenderPayloadJson, item.CreatedDate })
            .FirstOrDefaultAsync(cancellationToken);

        return await ReadAsync(companyId, Deserialize(message?.RenderPayloadJson), message?.CreatedDate ?? default, cancellationToken)
            ?? throw AppErrors.AiReportSourceNotFound;
    }

    /// <summary>Sohbette en son hazırlanan rapor ya da liste; son yanıtlarda yoksa null.</summary>
    internal async Task<AiMessageReport?> FindLatestAsync(Guid companyId, Guid conversationId, CancellationToken cancellationToken)
    {
        var messages = await messageRepository
            .GetWhere(item => item.ConversationId == conversationId && item.RenderPayloadJson != null, tracking: false)
            .OrderByDescending(item => item.CreatedDate)
            .Take(MaxSearchedMessages)
            .Select(item => new { item.RenderPayloadJson, item.CreatedDate })
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            if (await ReadAsync(companyId, Deserialize(message.RenderPayloadJson), message.CreatedDate, cancellationToken) is { } report)
                return report;
        }

        return null;
    }

    /// <param name="createdDate">Yanıtın yazıldığı an; listenin sabit tarihi bu güne göre döneme çevrilir.</param>
    internal async Task<AiMessageReport?> ReadAsync(Guid companyId, AiChatRenderPayload? payload, DateTime createdDate, CancellationToken cancellationToken)
    {
        if (payload?.Report is { } report)
        {
            return new AiMessageReport(
                report.Title,
                report.Definition,
                await reportRunner.SupportsPeriodAsync(companyId, report.Definition, cancellationToken),
                await reportRunner.GetFixedRangeAsync(companyId, report.Definition, cancellationToken),
                report.SavedReportId);
        }

        if (payload?.Export is not { } export)
            return null;

        var definition = new AiReportDefinition { Sources = [new AiReportSource(export.ToolName, export.Arguments)] };
        var range = await reportRunner.GetFixedRangeAsync(companyId, definition, cancellationToken);
        // Dönem, yanıtın yazıldığı güne göre anlaşılır: dün sorulan "bugünkü siparişler" raporu her gün o günü okur.
        var period = range is null ? null : AiReportPeriods.Infer(range, DateOnly.FromDateTime(createdDate.ToUniversalTime() + TurkeyOffset));
        var supportsPeriod = await reportRunner.SupportsPeriodAsync(companyId, definition, cancellationToken);
        return new AiMessageReport(Name: null, definition with { Period = period }, supportsPeriod, range, SavedReportId: null);
    }

    private static AiChatRenderPayload? Deserialize(string? payloadJson)
        => string.IsNullOrWhiteSpace(payloadJson) ? null : JsonSerializer.Deserialize<AiChatRenderPayload>(payloadJson);
}
