using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.DTOs.Billing;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Persistance.Concretes.Services.Check;

/// <inheritdoc />
public sealed class SmartAlertCheckService(
    IServiceScopeFactory scopeFactory,
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISubscriptionServiceGate serviceGate,
    IBackgroundJobService backgroundJobService,
    IOptions<SmartAlertCheckOptions> options,
    ILogger<SmartAlertCheckService> logger) : ISmartAlertCheckService
{
    /// <inheritdoc />
    public async Task<int> RunDueAsync(int? maxParallelism, CancellationToken cancellationToken = default)
    {
        var settings = await backgroundJobService.BindSettingsAsync(BackgroundJobCodes.SmartAlertCheck, options.Value, cancellationToken);
        var stoppedCompanyIds = await serviceGate.GetStoppedCompanyIdsAsync(AppCodes.SmartAlerts, cancellationToken);
        var companyIds = (await settingRepository.GetWhere(s => s.IsEnabled, tracking: false).Select(s => s.CompanyId).ToListAsync(cancellationToken))
            .Where(id => !stoppedCompanyIds.Contains(id))
            .ToList();

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, maxParallelism ?? settings.MaxParallelism),
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(companyIds, parallelOptions, async (companyId, ct) =>
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<SmartAlertCompanyChecker>().CheckAsync(companyId, settings, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Akıllı Uyarılar: şirket kontrol edilemedi. CompanyId={CompanyId}", companyId);
            }
        });

        return companyIds.Count;
    }
}
