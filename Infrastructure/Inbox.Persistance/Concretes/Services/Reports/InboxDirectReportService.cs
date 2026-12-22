using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Constants;
using Inbox.Domain.Entities;
using Inbox.Domain.Exceptions;
using Inbox.Persistance.Concretes.Services.Conversations;
using Microsoft.EntityFrameworkCore;

namespace Inbox.Persistance.Concretes.Services.Reports;

/// <inheritdoc />
/// <remarks>
/// Dönemin mesajları (yazışma, hesap, rol, zaman) tek sorguyla okunur, sayılar bellekte çıkarılır: yazışmanın sonucu (AI tek
/// başına mı, temsilci de mi yazdı) mesajlarının birlikte okunmasını ister. Kanal adına göre kod yoktur; yeni sosyal medya
/// kanalı (doğrudan mesaj adaptörü) eklenince raporda kendiliğinden çıkar.
/// </remarks>
public sealed class InboxDirectReportService(
    InboxAccessService accessService,
    IInboxRepository<InboxChannel> channelRepository,
    IInboxRepository<InboxConversation> conversationRepository,
    IInboxRepository<InboxMessage> messageRepository,
    IInboxReferenceRepository referenceRepository) : IInboxDirectReportService
{
    /// <summary>Dönem verilmezse bugünle birlikte son bu kadar gün.</summary>
    private const int DefaultDays = 30;
    private const int MaxDays = 366;
    /// <summary>Türkiye'de yaz saati yok (InboxQueries ile aynı fark).</summary>
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <inheritdoc />
    public async Task<InboxDirectReportResponse> GetReportAsync(Guid userId, InboxDirectReportRequest request, CancellationToken cancellationToken = default)
    {
        var access = await accessService.GetAsync(userId, cancellationToken);
        if (!access.Adapters.Any(a => a.ConversationTypeCode == InboxCodes.ConversationTypes.Direct))
            throw InboxErrors.DirectReportAccessDenied;

        var (start, end) = ResolveRange(request.StartDate, request.EndDate);
        var (from, to) = InboxQueries.DayRange(start, end);
        var conversations = DirectConversations(access);

        var rows = await messageRepository
            .GetWhere(m => m.SentDate >= from && m.SentDate < to, tracking: false)
            .Join(conversations.Where(c => !c.IsHidden), m => m.ConversationId, c => c.Id,
                (m, c) => new { m.ConversationId, c.ChannelId, m.RoleCode, m.SentDate })
            .Select(r => new MessageRow(r.ConversationId, r.ChannelId, r.RoleCode, r.SentDate))
            .ToListAsync(cancellationToken);

        var waiting = await conversations.WhereListed().WhereWaiting(DateTime.UtcNow).CountAsync(cancellationToken);

        var counted = rows
            .GroupBy(r => r.ConversationId)
            .Select(g => g.ToList())
            // Yalnız firmanın yazdığı (müşteri bu dönemde yazmamış) yazışma sayılmaz; mesajları toplamlarda yine sayılır.
            .Where(g => g.Any(IsCustomer))
            .Select(g => new ConversationResult(
                g[0].ChannelId,
                g.Count(IsCustomer),
                g.Any(r => r.RoleCode == InboxCodes.MessageRoles.Assistant),
                g.Any(IsAgent)))
            .ToList();

        var aiOnly = counted.Count(c => c.HasAssistant && !c.HasAgent);
        var agent = counted.Count(c => c.HasAgent);
        return new InboxDirectReportResponse(
            start,
            end,
            new InboxDirectReportTotals(
                counted.Count,
                rows.Count(IsCustomer),
                rows.Count(r => r.RoleCode == InboxCodes.MessageRoles.Assistant),
                rows.Count(IsAgent)),
            new InboxDirectReportResolution(aiOnly, agent, counted.Count - aiOnly - agent, Percent(aiOnly, counted.Count)),
            waiting,
            await ToPlatformsAsync(access.CompanyId, counted, cancellationToken),
            ToDays(start, end, rows));
    }

    /// <summary>Kullanıcının Sohbetler'de görebildiği sosyal medya yazışmaları.</summary>
    private IQueryable<InboxConversation> DirectConversations(InboxAccess access)
        => conversationRepository.GetAll(tracking: false)
            .WhereVisible(access)
            .Where(c => c.TypeCode == InboxCodes.ConversationTypes.Direct);

    /// <summary>Hesapların kanalı (eklentinin platformu); aynı kanalın hesapları toplanır, en çok yazışması olan önce.</summary>
    private async Task<IReadOnlyList<InboxDirectReportPlatform>> ToPlatformsAsync(
        Guid companyId, List<ConversationResult> counted, CancellationToken cancellationToken)
    {
        if (counted.Count == 0)
            return [];

        var channelIds = counted.Select(c => c.ChannelId).Distinct().ToList();
        var channels = await channelRepository
            .GetWhere(c => c.CompanyId == companyId && channelIds.Contains(c.Id), tracking: false)
            .Select(c => new { c.Id, c.ChannelCode, c.DisplayName, c.CompanyExtensionId })
            .ToListAsync(cancellationToken);
        var platforms = await referenceRepository.GetPlatformsAsync(
            channels.Where(c => c.CompanyExtensionId != null).Select(c => c.CompanyExtensionId!.Value).Distinct().ToList(),
            cancellationToken);

        // Eklentisi bulunamayan hesap kendi adıyla ayrı satırdır
        var platformOf = channels.ToDictionary(
            c => c.Id,
            c => c.CompanyExtensionId is { } extensionId && platforms.TryGetValue(extensionId, out var platform)
                ? new PlatformKey(platform.Code, platform.Name)
                : new PlatformKey(c.ChannelCode, c.DisplayName));

        return counted
            .Where(c => platformOf.ContainsKey(c.ChannelId))
            .GroupBy(c => platformOf[c.ChannelId])
            .Select(g => new InboxDirectReportPlatform(g.Key.Code, g.Key.Name, g.Count(), g.Sum(c => c.CustomerMessages)))
            .OrderByDescending(p => p.Conversations)
            .ThenBy(p => p.Name)
            .ToList();
    }

    /// <summary>Dönemin her günü (Türkiye); kaydı olmayan gün 0.</summary>
    private static IReadOnlyList<InboxDirectReportDay> ToDays(DateTime start, DateTime end, List<MessageRow> rows)
    {
        var byDay = rows
            .GroupBy(r => (r.SentDate + TurkeyOffset).Date)
            .ToDictionary(g => g.Key, g => new InboxDirectReportDay(
                g.Key,
                g.Where(IsCustomer).Select(r => r.ConversationId).Distinct().Count(),
                g.Count(IsCustomer),
                g.Count(r => r.RoleCode == InboxCodes.MessageRoles.Assistant)));

        var days = new List<InboxDirectReportDay>();
        for (var day = start; day <= end; day = day.AddDays(1))
            days.Add(byDay.GetValueOrDefault(day) ?? new InboxDirectReportDay(day, 0, 0, 0));
        return days;
    }

    private static (DateTime Start, DateTime End) ResolveRange(DateTime? startDate, DateTime? endDate)
    {
        var end = (endDate ?? (DateTime.UtcNow + TurkeyOffset)).Date;
        var start = (startDate ?? end.AddDays(1 - DefaultDays)).Date;
        if (start > end || (end - start).Days + 1 > MaxDays)
            throw InboxErrors.ReportRangeInvalid(MaxDays);
        return (start, end);
    }

    private static bool IsCustomer(MessageRow row) => row.RoleCode == InboxCodes.MessageRoles.Customer;

    /// <summary>Temsilci: panelden ya da kanalın kendi uygulamasından yazılan cevap.</summary>
    private static bool IsAgent(MessageRow row)
        => row.RoleCode is InboxCodes.MessageRoles.Agent or InboxCodes.MessageRoles.External;

    private static decimal Percent(int part, int total) => total > 0 ? Math.Round(part * 100m / total, 1) : 0m;

    private sealed record MessageRow(Guid ConversationId, Guid ChannelId, byte RoleCode, DateTime SentDate);

    private sealed record ConversationResult(Guid ChannelId, int CustomerMessages, bool HasAssistant, bool HasAgent);

    private sealed record PlatformKey(string Code, string Name);
}
