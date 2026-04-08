using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.ImageSearch;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Common
{
    /// <summary>
    /// Feed senkronizasyon işlemlerini arka planda yönetir ve ilerleme takibi sağlar.
    /// </summary>
    public sealed class FeedSyncJobService : IFeedSyncJobService
    {
        private readonly IFeedSyncJobRepository _jobRepo;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FeedSyncJobService> _logger;

        public FeedSyncJobService(
            IFeedSyncJobRepository jobRepo,
            IServiceScopeFactory scopeFactory,
            ILogger<FeedSyncJobService> logger)
        {
            _jobRepo = jobRepo;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<FeedSyncJobResponse> StartSyncJobAsync(
            Guid companyId,
            Guid integrationId,
            Guid integrationUserId,
            string feedUrl,
            CancellationToken ct = default)
        {
            // Aynı company için aktif (Pending veya Running) job var mı kontrol et
            var activeJob = await _jobRepo
                .GetWhere(
                    j => j.CompanyId == companyId
                         && (j.Status == "Pending" || j.Status == "Running"),
                    tracking: false)
                .FirstOrDefaultAsync(ct);

            if (activeJob is not null)
            {
                _logger.LogWarning(
                    "Şirketin aktif sync job'ı bitmeden yeni job başlatılamaz. CompanyId: {CompanyId}, JobId: {JobId}, IntegrationId: {IntegrationId}",
                    companyId, activeJob.Id, activeJob.IntegrationId);

                return MapToResponse(activeJob);
            }

            // Yeni job oluştur
            var job = new FeedSyncJob
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                IntegrationId = integrationId,
                IntegrationUserId = integrationUserId,
                FeedUrl = feedUrl,
                Status = "Pending",
                ProgressPercent = 0,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _jobRepo.AddAsync(job);
            await _jobRepo.SaveChangesAsync();

            _logger.LogInformation(
                "Yeni sync job oluşturuldu. JobId: {JobId}, CompanyId: {CompanyId}, IntegrationUserId: {IntegrationUserId}",
                job.Id, companyId, integrationUserId);

            // Arka planda işlemi başlat
            var jobId = job.Id;
            _ = Task.Run(() => ExecuteSyncJobAsync(jobId, feedUrl, companyId, integrationUserId));

            return MapToResponse(job);
        }

        /// <inheritdoc />
        public async Task<FeedSyncJobResponse?> GetLatestJobAsync(
            Guid companyId,
            Guid? integrationId = null,
            CancellationToken ct = default)
        {
            var query = _jobRepo.GetWhere(
                j => j.CompanyId == companyId,
                tracking: false);

            if (integrationId.HasValue)
            {
                query = query.Where(j => j.IntegrationId == integrationId.Value);
            }

            var job = await query
                .OrderByDescending(j => j.CreatedDate)
                .FirstOrDefaultAsync(ct);

            return job is null ? null : MapToResponse(job);
        }

        /// <summary>
        /// Arka planda sync+index işlemini yürütür ve ilerlemeyi DB'ye yazar.
        /// </summary>
        private async Task ExecuteSyncJobAsync(
            Guid jobId,
            string feedUrl,
            Guid companyId,
            Guid integrationUserId)
        {
            // Yeni scope oluştur (arka plan thread'i için bağımsız DbContext)
            using var scope = _scopeFactory.CreateScope();
            var jobRepo = scope.ServiceProvider.GetRequiredService<IFeedSyncJobRepository>();
            var xmlFeedService = scope.ServiceProvider.GetRequiredService<IXmlFeedService>();
            var indexingService = scope.ServiceProvider.GetRequiredService<IProductIndexingService>();

            FeedSyncJob? job = null;

            try
            {
                job = await jobRepo.GetByIdAsync(jobId);
                if (job is null) return;

                // Running durumuna geçir
                job.Status = "Running";
                job.StartedAt = DateTime.Now;
                job.UpdatedDate = DateTime.Now;
                jobRepo.Update(job);
                await jobRepo.SaveChangesAsync();

                _logger.LogInformation("Sync job başlatıldı. JobId: {JobId}", jobId);

                // ── ADIM 1: Feed sync ──
                job.ProgressPercent = 10;
                job.UpdatedDate = DateTime.Now;
                jobRepo.Update(job);
                await jobRepo.SaveChangesAsync();

                var syncResult = await xmlFeedService.SyncFeedAsync(feedUrl, companyId, integrationUserId);

                job.TotalInFeed = syncResult.TotalInFeed;
                job.NewProductCount = syncResult.NewProducts;
                job.UpdatedProductCount = syncResult.UpdatedProducts;
                job.ProcessedCount = syncResult.NewProducts + syncResult.UpdatedProducts + syncResult.StockChangedProducts;
                job.ProgressPercent = 50;
                job.UpdatedDate = DateTime.Now;

                if (syncResult.Errors.Count > 0)
                {
                    job.ErrorCount = syncResult.Errors.Count;
                    job.ErrorMessages = JsonSerializer.Serialize(syncResult.Errors);
                }

                jobRepo.Update(job);
                await jobRepo.SaveChangesAsync();

                _logger.LogInformation(
                    "Feed sync tamamlandı. JobId: {JobId}, Yeni: {New}, Güncellenen: {Updated}",
                    jobId, syncResult.NewProducts, syncResult.UpdatedProducts);

                // ── ADIM 2: Indexleme ──
                job.ProgressPercent = 60;
                job.UpdatedDate = DateTime.Now;
                jobRepo.Update(job);
                await jobRepo.SaveChangesAsync();

                var indexResult = await indexingService.IndexAllPendingAsync(50);

                job.IndexedCount = indexResult.SuccessCount;
                job.ProgressPercent = 100;
                job.Status = "Completed";
                job.CompletedAt = DateTime.Now;
                job.UpdatedDate = DateTime.Now;

                if (indexResult.Errors.Count > 0)
                {
                    var existingErrors = string.IsNullOrWhiteSpace(job.ErrorMessages)
                        ? new List<string>()
                        : JsonSerializer.Deserialize<List<string>>(job.ErrorMessages) ?? [];
                    existingErrors.AddRange(indexResult.Errors);
                    job.ErrorCount = existingErrors.Count;
                    job.ErrorMessages = JsonSerializer.Serialize(existingErrors);
                }

                jobRepo.Update(job);
                await jobRepo.SaveChangesAsync();

                _logger.LogInformation(
                    "Sync job tamamlandı. JobId: {JobId}, Indexed: {Indexed}",
                    jobId, indexResult.SuccessCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sync job başarısız. JobId: {JobId}", jobId);

                try
                {
                    if (job is not null)
                    {
                        job.Status = "Failed";
                        job.CompletedAt = DateTime.Now;
                        job.UpdatedDate = DateTime.Now;
                        job.ErrorCount++;

                        var existingErrors = string.IsNullOrWhiteSpace(job.ErrorMessages)
                            ? new List<string>()
                            : JsonSerializer.Deserialize<List<string>>(job.ErrorMessages) ?? [];
                        existingErrors.Add(ex.Message);
                        job.ErrorMessages = JsonSerializer.Serialize(existingErrors);

                        jobRepo.Update(job);
                        await jobRepo.SaveChangesAsync();
                    }
                }
                catch (Exception innerEx)
                {
                    _logger.LogError(innerEx, "Sync job hata durumu güncellenemedi. JobId: {JobId}", jobId);
                }
            }
        }

        private static FeedSyncJobResponse MapToResponse(FeedSyncJob job)
        {
            var errors = string.IsNullOrWhiteSpace(job.ErrorMessages)
                ? []
                : JsonSerializer.Deserialize<List<string>>(job.ErrorMessages) ?? [];

            return new FeedSyncJobResponse(
                JobId: job.Id,
                CompanyId: job.CompanyId,
                IntegrationId: job.IntegrationId,
                Status: job.Status,
                ProgressPercent: job.ProgressPercent,
                TotalInFeed: job.TotalInFeed,
                ProcessedCount: job.ProcessedCount,
                IndexedCount: job.IndexedCount,
                NewProductCount: job.NewProductCount,
                UpdatedProductCount: job.UpdatedProductCount,
                ErrorCount: job.ErrorCount,
                Errors: errors,
                StartedAt: job.StartedAt,
                CompletedAt: job.CompletedAt,
                CreatedDate: job.CreatedDate);
        }
    }
}
