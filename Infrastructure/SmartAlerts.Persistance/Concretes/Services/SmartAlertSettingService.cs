using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Domain.Exceptions;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Reading;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertSettingService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertRepository<SmartAlert> alertRepository,
    SmartAlertProductReader productReader,
    IBackgroundJobService backgroundJobService,
    ILogger<SmartAlertSettingService> logger) : ISmartAlertSettingService
{
    /// <inheritdoc />
    public async Task<SmartAlertOverviewResponse> GetOverviewAsync(Guid userId, CancellationToken cancellationToken = default)
        => await BuildOverviewAsync(await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<SmartAlertOverviewResponse> SaveAsync(Guid userId, SaveSmartAlertSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var channels = await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken);
        var selectedIds = (request.SourceIds ?? []).ToHashSet();
        if (selectedIds.Any(id => channels.All(c => c.CompanyExtensionId != id)))
            throw SmartAlertErrors.SourceInvalid;
        if (request.IsEnabled && selectedIds.Count == 0)
            throw SmartAlertErrors.SourceRequired;

        var now = DateTime.UtcNow;
        await SaveSettingAsync(companyId, request.IsEnabled, now);
        await SaveSourcesAsync(companyId, selectedIds, now, cancellationToken);
        if (!request.IsEnabled)
            await ResolveOpenAlertsAsync(companyId, now, cancellationToken);
        await settingRepository.SaveChangesAsync();

        if (request.IsEnabled)
            await StartJobAsync(cancellationToken);

        return await BuildOverviewAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RequestCheckAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        if (!await settingRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false).AnyAsync(cancellationToken))
            throw SmartAlertErrors.AppDisabled;

        // Son okuma zamanı silinen kanal sıradaki turda okunur; nereden devam edeceği ve son hatası korunur.
        await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.LastOrderRunDate, (DateTime?)null)
                .SetProperty(s => s.LastProductRunDate, (DateTime?)null), cancellationToken);
        await StartJobAsync(cancellationToken);
    }

    private async Task SaveSettingAsync(Guid companyId, bool isEnabled, DateTime now)
    {
        var setting = await settingRepository.GetSingleAsync(s => s.CompanyId == companyId);
        if (setting is null)
        {
            setting = new SmartAlertSetting { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };
            await settingRepository.AddAsync(setting);
        }

        if (isEnabled && !setting.IsEnabled)
            setting.ActivatedDate = now;
        setting.IsEnabled = isEnabled;
        setting.UpdatedDate = now;
    }

    private async Task SaveSourcesAsync(Guid companyId, HashSet<Guid> selectedIds, DateTime now, CancellationToken cancellationToken)
    {
        var sources = await sourceRepository.GetWhere(s => s.CompanyId == companyId).ToListAsync(cancellationToken);
        foreach (var source in sources.Where(s => s.IsEnabled != selectedIds.Contains(s.CompanyExtensionId)))
        {
            source.IsEnabled = !source.IsEnabled;
            source.UpdatedDate = now;
            // Yeniden seçilen kanal beklemeden okunur; eski hata sayısı yeni başlangıcı etkilemez.
            source.LastOrderRunDate = null;
            source.LastProductRunDate = null;
            source.OrderFailureCount = 0;
            source.ProductFailureCount = 0;
        }

        foreach (var id in selectedIds.Where(id => sources.All(s => s.CompanyExtensionId != id)))
        {
            await sourceRepository.AddAsync(new SmartAlertSource
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CompanyExtensionId = id,
                IsEnabled = true,
                CreatedDate = now,
                UpdatedDate = now
            });
        }
    }

    private async Task ResolveOpenAlertsAsync(Guid companyId, DateTime now, CancellationToken cancellationToken)
    {
        var open = await alertRepository.GetWhere(a => a.CompanyId == companyId && a.ResolvedDate == null).ToListAsync(cancellationToken);
        foreach (var alert in open)
        {
            alert.ResolvedDate = now;
            alert.UpdatedDate = now;
        }
    }

    /// <summary>Görevi öne alır. Görev kapalıysa ayar yine kaydedilmiştir; kontrol görev açılınca başlar.</summary>
    private async Task StartJobAsync(CancellationToken cancellationToken)
    {
        try
        {
            await backgroundJobService.RunNowAsync(BackgroundJobCodes.SmartAlertCheck, cancellationToken);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Akıllı Uyarılar: kontrol görevi öne alınamadı.");
        }
    }

    private async Task<SmartAlertOverviewResponse> BuildOverviewAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var setting = await settingRepository.GetSingleAsync(s => s.CompanyId == companyId, tracking: false);
        var channels = await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken);
        var states = await sourceRepository.GetWhere(s => s.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(s => s.CompanyExtensionId, cancellationToken);
        var sources = channels.Select(c => MapSource(c, states.GetValueOrDefault(c.CompanyExtensionId))).ToList();

        var alerts = alertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false);
        var openCount = await alerts.CountAsync(a => a.ResolvedDate == null && a.DismissedDate == null, cancellationToken);
        var todayStart = SmartAlertTime.TodayStartUtc();
        var openedToday = await alerts.CountAsync(a => a.CreatedDate >= todayStart, cancellationToken);

        return new SmartAlertOverviewResponse(
            setting?.IsEnabled ?? false,
            setting?.ActivatedDate,
            sources,
            openCount,
            openedToday,
            sources.Where(s => s is { IsSelected: true, IsCatchingUp: false }).Max(s => s.LastOrderDate),
            setting?.IsEnabled == true ? BuildWarnings(sources) : []);
    }

    private SmartAlertSourceResponse MapSource(SmartAlertChannel channel, SmartAlertSource? state) => new(
        channel.CompanyExtensionId,
        channel.ProviderCode,
        channel.Name,
        state?.IsEnabled ?? false,
        channel.IsReady,
        productReader.IsSupported(channel.ProviderCode),
        SmartAlertChannels.Get(channel.ProviderCode).HasShipDeadline,
        state?.LastOrderSuccessDate,
        state is not null && SmartAlertReadWindow.IsCatchingUp(channel, state, DateTime.UtcNow),
        state?.LastOrderError,
        state?.LastProductSuccessDate,
        state?.LastProductError);

    private static List<string> BuildWarnings(List<SmartAlertSourceResponse> sources)
    {
        var selected = sources.Where(s => s.IsSelected).ToList();
        if (selected.Count == 0)
            return ["İzlenen satış kanalı yok; uyarı verilemez."];

        return selected
            .Where(s => !s.IsReady)
            .Select(s => $"{s.Name} bağlantısı test edilmemiş ya da testi geçmemiş; bu kanal okunmuyor.")
            .ToList();
    }
}
