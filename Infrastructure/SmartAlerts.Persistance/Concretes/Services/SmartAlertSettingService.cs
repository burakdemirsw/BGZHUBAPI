using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Webhook;
using Microsoft.EntityFrameworkCore;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Domain.Entities;
using SmartAlerts.Domain.Exceptions;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Evaluation;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Webhook;

namespace SmartAlerts.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class SmartAlertSettingService(
    ISmartAlertReferenceRepository referenceRepository,
    ISmartAlertRepository<SmartAlertSetting> settingRepository,
    ISmartAlertRepository<SmartAlertSource> sourceRepository,
    ISmartAlertRepository<SmartAlertAutomation> automationRepository,
    ISmartAlertRepository<SmartAlert> alertRepository,
    ISmartAlertProductRepository productRepository,
    SmartAlertExpiry expiry,
    SmartAlertWebhookQueue queue,
    IExtensionWebhookService webhookService) : ISmartAlertSettingService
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

        // Yeni seçilen sitede ve uygulama açılırken adresler siteye kaydedilir (kayıtlıysa yalnız kontrol edilir); kapatırken siteye
        // gidilmez. Kayıt siteye yazılamazsa seçim de kaydedilmez: bildirim gelmeyen site izleniyor görünmesin.
        var watchedIds = await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled, tracking: false)
            .Select(s => s.CompanyExtensionId)
            .ToListAsync(cancellationToken);
        await SubscribeAsync(
            companyId,
            channels.Where(c => selectedIds.Contains(c.CompanyExtensionId) && (request.IsEnabled || !watchedIds.Contains(c.CompanyExtensionId))),
            cancellationToken);

        var now = DateTime.UtcNow;
        await SaveSettingAsync(companyId, request.IsEnabled, now);
        var toSync = await SaveSourcesAsync(companyId, selectedIds, now, cancellationToken);
        if (!request.IsEnabled)
            await ResolveOpenAlertsAsync(companyId, now, cancellationToken);
        await settingRepository.SaveChangesAsync();

        // Yeni seçilen sitenin ürün listesi okunur: ürün seçilebilsin, sonraki değişiklikler öncekiyle karşılaştırılabilsin.
        foreach (var companyExtensionId in toSync)
            queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.ProductSync, companyId, companyExtensionId));

        return await BuildOverviewAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SmartAlertOverviewResponse> RequestProductSyncAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var sources = await sourceRepository.GetWhere(s => s.CompanyId == companyId && s.IsEnabled).ToListAsync(cancellationToken);
        if (sources.Count == 0)
            throw SmartAlertErrors.NoSourceSelected;

        var now = DateTime.UtcNow;
        foreach (var source in sources)
            RequestSync(source, now);
        await sourceRepository.SaveChangesAsync();

        foreach (var source in sources)
            queue.Enqueue(new SmartAlertNotice(SmartAlertNoticeKind.ProductSync, companyId, source.CompanyExtensionId));
        return await BuildOverviewAsync(companyId, cancellationToken);
    }

    /// <summary>
    /// Bildirim adreslerini bizim kaydettiğimiz sitelerde (ikas, Shopify) adresleri siteye kaydeder; kayıtlıysa yalnız kontrol eder. Bağlantısı
    /// testi geçmemiş site atlanır (bildirimi zaten işlenmez); test geçince yapılan ilk kayıtta yazılır.
    /// </summary>
    private async Task SubscribeAsync(Guid companyId, IEnumerable<SmartAlertChannel> channels, CancellationToken cancellationToken)
    {
        foreach (var channel in channels.Where(c => c.IsReady))
        {
            if (SmartAlertChannels.Get(channel.ProviderCode).SubscribedResources is { Count: > 0 } resources)
                await webhookService.SubscribeAsync(companyId, channel.CompanyExtensionId, resources, cancellationToken);
        }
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

    /// <summary>Site seçimini yazar; ürün listesi okunacak (yeni ya da yeniden seçilen) siteleri döner.</summary>
    private async Task<List<Guid>> SaveSourcesAsync(Guid companyId, HashSet<Guid> selectedIds, DateTime now, CancellationToken cancellationToken)
    {
        var sources = await sourceRepository.GetWhere(s => s.CompanyId == companyId).ToListAsync(cancellationToken);
        var toSync = new List<Guid>();
        foreach (var source in sources.Where(s => s.IsEnabled != selectedIds.Contains(s.CompanyExtensionId)))
        {
            source.IsEnabled = !source.IsEnabled;
            source.UpdatedDate = now;
            if (source.IsEnabled)
            {
                RequestSync(source, now);
                toSync.Add(source.CompanyExtensionId);
            }
        }

        foreach (var id in selectedIds.Where(id => sources.All(s => s.CompanyExtensionId != id)))
        {
            var source = new SmartAlertSource { Id = Guid.NewGuid(), CompanyId = companyId, CompanyExtensionId = id, IsEnabled = true, CreatedDate = now };
            RequestSync(source, now);
            await sourceRepository.AddAsync(source);
            toSync.Add(id);
        }

        return toSync;
    }

    /// <summary>Okuma istendi: eski hata ve hata sayısı yeni okumayı etkilemez.</summary>
    private static void RequestSync(SmartAlertSource source, DateTime now)
    {
        source.LastProductRunDate = now;
        source.LastProductError = null;
        source.ProductFailureCount = 0;
        source.UpdatedDate = now;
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

    private async Task<SmartAlertOverviewResponse> BuildOverviewAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await expiry.ResolveExpiredAsync(companyId, cancellationToken);

        var setting = await settingRepository.GetSingleAsync(s => s.CompanyId == companyId, tracking: false);
        var channels = await referenceRepository.GetChannelsAsync(companyId, SmartAlertChannels.Codes, cancellationToken);
        var states = await sourceRepository.GetWhere(s => s.CompanyId == companyId, tracking: false)
            .ToDictionaryAsync(s => s.CompanyExtensionId, cancellationToken);
        var productCounts = await productRepository.CountBySiteAsync(companyId, cancellationToken);
        var sources = channels
            .Select(c => MapSource(c, states.GetValueOrDefault(c.CompanyExtensionId), productCounts.GetValueOrDefault(c.CompanyExtensionId)))
            .ToList();

        var automations = automationRepository.GetWhere(a => a.CompanyId == companyId, tracking: false);
        var automationCount = await automations.CountAsync(cancellationToken);
        var today = SmartAlertTime.Today();
        var enabledCount = await automations.CountAsync(a => a.IsEnabled && (a.EndDate == null || a.EndDate >= today), cancellationToken);

        var alerts = alertRepository.GetWhere(a => a.CompanyId == companyId, tracking: false);
        var openCount = await alerts.CountAsync(a => a.ResolvedDate == null && a.DismissedDate == null, cancellationToken);
        var todayStart = SmartAlertTime.TodayStartUtc();
        var openedToday = await alerts.CountAsync(a => a.CreatedDate >= todayStart, cancellationToken);

        return new SmartAlertOverviewResponse(
            setting?.IsEnabled ?? false,
            setting?.ActivatedDate,
            sources,
            automationCount,
            enabledCount,
            openCount,
            openedToday,
            setting?.IsEnabled == true ? BuildWarnings(sources, enabledCount) : []);
    }

    private static SmartAlertSourceResponse MapSource(SmartAlertChannel channel, SmartAlertSource? state, int productCount) => new(
        channel.CompanyExtensionId,
        channel.ProviderCode,
        channel.Name,
        state?.IsEnabled ?? false,
        channel.IsReady,
        state is { IsEnabled: true, LastProductRunDate: { } runDate, LastProductError: null }
            && (state.LastProductSuccessDate is null || state.LastProductSuccessDate < runDate),
        state?.LastProductSuccessDate,
        state?.LastProductError,
        productCount);

    private static List<string> BuildWarnings(List<SmartAlertSourceResponse> sources, int enabledAutomationCount)
    {
        var selected = sources.Where(s => s.IsSelected).ToList();
        if (selected.Count == 0)
            return ["İzlenen site yok; uyarı verilemez."];

        var warnings = selected
            .Where(s => !s.IsReady)
            .Select(s => $"{s.Name} bağlantısı test edilmemiş ya da testi geçmemiş; bu sitenin bildirimleri işlenmiyor.")
            .ToList();
        if (enabledAutomationCount == 0)
            warnings.Add("Açık otomasyon yok; Otomasyonlar ekranından bir otomasyon kurun, kapalı olanı açın ya da süresi dolanın bitiş tarihini ileri alın.");
        return warnings;
    }
}
