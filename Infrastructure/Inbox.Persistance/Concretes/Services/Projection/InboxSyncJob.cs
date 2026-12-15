using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Inbox.Persistance.Concretes.Services.Projection;

/// <summary>
/// Mesaj Merkezi eşitlemesinin zamanlanmış işi (dbo.BackgroundJobs: INBOX_SYNC). İlk çalışmalarda geçmiş soruları ve
/// sohbetleri aktarır, sonra yalnız anlık aktarımda kaçanları yakalar. Takip dbo.InboxSyncStates'tedir.
/// </summary>
public sealed class InboxSyncJob(
    IEnumerable<IInboxChannelAdapter> adapters,
    IInboxRepository<InboxSyncState> stateRepository,
    IInboxProjector projector,
    IInboxNotifier notifier,
    IBackgroundJobService backgroundJobService,
    IOptions<InboxSyncOptions> options,
    ILogger<InboxSyncJob> logger) : IScheduledJob
{
    /// <summary>Uzun süren bir kayıt, tarihi okunduktan sonra yazılmış olabilir; güncel turda bu kadar geriden başlanır.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(10);

    /// <summary>Bundan eski mesaj açık ekranlara bildirilmez: geçmişin aktarımı ekranları sürekli yeniletmesin.</summary>
    private static readonly TimeSpan NotifyWindow = TimeSpan.FromMinutes(30);

    private readonly InboxSyncOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.InboxSync,
        "Sohbetler eşitlemesi",
        "Pazaryeri sorularını ve site sohbetlerini Sohbetler ekranının ortak listesinde toplar; anlık aktarımda kaçanları yakalar (takip: dbo.InboxSyncStates).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        1800,
        [
            BackgroundJobSettingSeed.Int(nameof(InboxSyncOptions.BatchSize), "Tur başına kayıt", "Bir çalışmada her kaynaktan aktarılan en fazla kayıt.", _defaults.BatchSize, 50, 20000),
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.InboxSync, _defaults, cancellationToken);
        var changed = 0;
        foreach (var adapter in adapters)
            changed += await SyncAsync(adapter, settings.BatchSize, cancellationToken);
        return changed;
    }

    /// <summary>Kaynağın sıradaki kayıtlarını işler, değişen kayıt sayısını döner.</summary>
    private async Task<int> SyncAsync(IInboxChannelAdapter adapter, int batchSize, CancellationToken cancellationToken)
    {
        var state = await GetStateAsync(adapter.SourceCode, cancellationToken);
        var since = state.HasMore ? state.LastSourceDate : state.LastSourceDate - Overlap;
        var changes = (await adapter.GetChangesAsync(since, batchSize, cancellationToken)).ToList();
        if (changes.Count == 0)
            return 0;

        var lastDate = changes[^1].UpdatedDate;
        var hasMore = changes.Count >= batchSize;
        // Toplu yazılan kayıtların tarihi aynıdır; sayfa sınırı bu grubu bölmesin.
        if (hasMore)
            changes = changes.UnionBy(await adapter.GetChangesAtAsync(lastDate, cancellationToken), c => c.SourceId).ToList();

        var changed = 0;
        foreach (var change in changes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var result = await projector.ProjectAsync(adapter.SourceCode, change.SourceId, cancellationToken);
                if (result is null)
                    continue;

                changed++;
                if (result.LastMessageDate >= DateTime.UtcNow - NotifyWindow)
                    await notifier.NotifyAsync(result.CompanyId, InboxNotifications.From(result));
            }
            catch (DbUpdateException ex)
            {
                // Tek kaydın verisi yazılamadıysa kalanlar beklemez; bağlantı / tablo hatası ise turu durdurur (kaldığı yer ilerlemez).
                logger.LogError(ex, "Mesaj Merkezi: kayıt eşitlenemedi, atlandı. Source={SourceCode}, Id={SourceId}", adapter.SourceCode, change.SourceId);
            }
        }

        state.LastSourceDate = state.LastSourceDate is { } current && current > lastDate ? current : lastDate;
        state.HasMore = hasMore;
        state.UpdatedDate = DateTime.UtcNow;
        await stateRepository.SaveChangesAsync();
        return changed;
    }

    private async Task<InboxSyncState> GetStateAsync(string sourceCode, CancellationToken cancellationToken)
    {
        var state = await stateRepository.GetWhere(s => s.SourceCode == sourceCode).FirstOrDefaultAsync(cancellationToken);
        if (state is not null)
            return state;

        var now = DateTime.UtcNow;
        state = new InboxSyncState { Id = Guid.NewGuid(), SourceCode = sourceCode, HasMore = true, CreatedDate = now, UpdatedDate = now };
        await stateRepository.AddAsync(state);
        return state;
    }
}
