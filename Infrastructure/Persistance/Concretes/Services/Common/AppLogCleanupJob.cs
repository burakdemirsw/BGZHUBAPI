#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Logging;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Common;

/// <summary>
/// Sistem kayıtları temizliği (dbo.BackgroundJobs: APP_LOG_CLEANUP, varsayılan günde bir). Saklama süresi dolan
/// dbo.AppLogs satırlarını küçük parçalarla siler; tablo kilitlenmez, istekler beklemez.
/// </summary>
public sealed class AppLogCleanupJob(
    AIMessageDbContext context,
    IBackgroundJobService backgroundJobService,
    IOptions<AppLogCleanupOptions> options) : IScheduledJob
{
    // SQL Server yaklaşık 5000 kilitte tablo kilidine geçer; parça bunun altında kalır.
    private const int BatchSize = 2000;
    private static readonly TimeSpan BatchPause = TimeSpan.FromMilliseconds(100);

    private readonly AppLogCleanupOptions _defaults = options.Value;

    public BackgroundJobDefinition Definition => new(
        BackgroundJobCodes.AppLogCleanup,
        "Sistem kayıtları temizliği",
        "Saklama süresi dolan istek, hata ve uyarı kayıtlarını siler (dbo.AppLogs).",
        _defaults.Enabled,
        _defaults.PollSeconds,
        null,
        _defaults.LockMinutes * 60,
        [
            BackgroundJobSettingSeed.Int(nameof(AppLogCleanupOptions.RequestRetentionDays), "İstek kayıtları (gün)",
                "Hatalı ve yavaş istek kayıtları bu kadar gün saklanır.", _defaults.RequestRetentionDays, 1, 365),
            BackgroundJobSettingSeed.Int(nameof(AppLogCleanupOptions.ErrorRetentionDays), "Hata ve uyarılar (gün)",
                "Hata, uyarı ve bilgi kayıtları bu kadar gün saklanır.", _defaults.ErrorRetentionDays, 1, 730),
            BackgroundJobSettingSeed.Int(nameof(AppLogCleanupOptions.MaxRowsPerRun), "Tur başına silinen kayıt",
                "Bir çalışmada silinen en fazla kayıt; kalanı sonraki çalışmada silinir.", _defaults.MaxRowsPerRun, BatchSize, 5000000)
        ]);

    public async Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.AppLogCleanup, _defaults, cancellationToken);

        // CreatedDate sunucu saatiyle yazılır (LogService)
        var requestCutoff = DateTime.Now.AddDays(-settings.RequestRetentionDays);
        var errorCutoff = DateTime.Now.AddDays(-settings.ErrorRetentionDays);

        var deleted = await DeleteInBatchesAsync(
            take => context.Database.ExecuteSqlAsync(
                $"DELETE TOP ({take}) FROM dbo.AppLogs WHERE CreatedDate < {requestCutoff} AND [Level] = {AppLogLevels.Request}",
                cancellationToken),
            settings.MaxRowsPerRun,
            cancellationToken);

        deleted += await DeleteInBatchesAsync(
            take => context.Database.ExecuteSqlAsync(
                $"DELETE TOP ({take}) FROM dbo.AppLogs WHERE CreatedDate < {errorCutoff} AND [Level] <> {AppLogLevels.Request}",
                cancellationToken),
            settings.MaxRowsPerRun - deleted,
            cancellationToken);

        return deleted;
    }

    /// <summary>Silinecek satır kalmayana ya da sınıra ulaşılana kadar parça parça siler; silinen satır sayısını döner.</summary>
    private static async Task<int> DeleteInBatchesAsync(Func<int, Task<int>> deleteBatch, int limit, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < limit)
        {
            var take = Math.Min(BatchSize, limit - total);
            var affected = await deleteBatch(take);
            total += affected;
            if (affected < take)
                break;

            await Task.Delay(BatchPause, cancellationToken);
        }

        return total;
    }
}
