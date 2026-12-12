using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Constants;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsSettingService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository,
    IOrderSmsRepository<OrderSmsTemplate> templateRepository,
    IOrderSmsRepository<OrderSmsCargoMapping> cargoMappingRepository,
    IOrderSmsRepository<OrderSmsSyncState> stateRepository,
    IOrderSmsRepository<OrderSmsMessage> messageRepository,
    IEnumerable<IOrderSmsOrderSource> sources,
    IBackgroundJobService backgroundJobService,
    ILogger<OrderSmsSettingService> logger) : IOrderSmsSettingService
{
    /// <summary>Başarısız sayısı bu kadar gün geriye bakar (panel kartı).</summary>
    private const int FailedLookbackDays = 7;

    /// <summary>Siparişleri okunabilen e-ticaret siteleri: kayıtlı her kaynak uyarlayıcısı bir site.</summary>
    private readonly string[] supportedSourceCodes = sources.Select(s => s.ProviderCode).Distinct().ToArray();

    /// <inheritdoc />
    public async Task<OrderSmsSettingsResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        return await BuildResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderSmsSettingsResponse> SaveAsync(Guid userId, SaveOrderSmsSettingsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);

        if (request.IsEnabled && (request.SourceCompanyExtensionId is null || request.SmsCompanyExtensionId is null))
            throw OrderSmsErrors.SettingsIncomplete;

        // Kapatırken eklentinin şirkette kapanmış olması engel değildir; açarken ikisi de kullanılabilir olmalıdır.
        if (request.SourceCompanyExtensionId is { } sourceId
            && !await IsValidExtensionAsync(companyId, sourceId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes, request.IsEnabled, cancellationToken))
            throw OrderSmsErrors.SourceExtensionInvalid;

        if (request.SmsCompanyExtensionId is { } smsId
            && !await IsValidExtensionAsync(companyId, smsId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All, request.IsEnabled, cancellationToken))
            throw OrderSmsErrors.SmsExtensionInvalid;

        var now = DateTime.UtcNow;
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken);

        if (setting is null)
        {
            setting = new OrderSmsSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedUserId = userId,
                CreatedDate = now,
            };
            await settingRepository.AddAsync(setting);
        }

        // Kapalıdan açığa geçişte ya da site değişince tarama o andan başlar: önceki siparişlere toplu SMS gitmez.
        var sourceChanged = setting.SourceCompanyExtensionId != request.SourceCompanyExtensionId;
        if (request.IsEnabled && (!setting.IsEnabled || sourceChanged))
            setting.ActivatedDate = now;

        setting.IsEnabled = request.IsEnabled;
        setting.SourceCompanyExtensionId = request.SourceCompanyExtensionId;
        setting.SmsCompanyExtensionId = request.SmsCompanyExtensionId;
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;

        await settingRepository.SaveChangesAsync();
        logger.LogInformation(
            "E-Ticaret SMS ayarı kaydedildi. CompanyId={CompanyId}, IsEnabled={IsEnabled}, UserId={UserId}",
            companyId, setting.IsEnabled, userId);

        return await BuildResponseAsync(companyId, setting, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderSmsStatusResponse> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);

        var warnings = new List<string>();
        var isEnabled = setting?.IsEnabled ?? false;
        if (!isEnabled)
            warnings.Add("Modül kapalı; siparişler için SMS gönderilmiyor.");

        var isSourceReady = await CheckExtensionAsync(
            companyId, setting?.SourceCompanyExtensionId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes,
            "E-ticaret sitesi seçilmedi.", "e-ticaret sitesi", warnings, cancellationToken);

        var isSmsReady = await CheckExtensionAsync(
            companyId, setting?.SmsCompanyExtensionId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All,
            "SMS terminali seçilmedi.", "SMS terminali", warnings, cancellationToken);

        var isJobEnabled = await IsJobEnabledAsync(cancellationToken);
        if (!isJobEnabled)
            warnings.Add("E-Ticaret SMS gönderimi arka plan işi kapalı; Arka Plan Servisleri ekranından açılmalıdır.");

        // Metinler siteye bağlıdır: yalnız seçili sitenin açık metinleri sayılır.
        var selectedSourceId = setting?.SourceCompanyExtensionId;
        var activeTemplateCount = selectedSourceId is null
            ? 0
            : await templateRepository
                .GetWhere(t => t.CompanyId == companyId && t.SourceCompanyExtensionId == selectedSourceId && t.IsActive, tracking: false)
                .CountAsync(cancellationToken);
        if (activeTemplateCount == 0)
            warnings.Add("Hiçbir sipariş durumu için SMS açık değil; SMS Metinleri ekranından en az bir durumu açın.");

        var unmappedCargoCount = 0;
        OrderSmsSyncState? state = null;
        if (setting?.SourceCompanyExtensionId is { } sourceId)
        {
            unmappedCargoCount = await cargoMappingRepository
                .GetWhere(c => c.CompanyId == companyId && c.SourceCompanyExtensionId == sourceId && c.CargoExtensionId == null, tracking: false)
                .CountAsync(cancellationToken);

            state = await stateRepository
                .GetWhere(s => s.SourceCompanyExtensionId == sourceId, tracking: false)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var todayStart = OrderSmsTime.TodayStartUtc();
        var failedSince = DateTime.UtcNow.AddDays(-FailedLookbackDays);
        var messages = messageRepository.GetWhere(m => m.CompanyId == companyId, tracking: false);

        var sentTodayCount = await messages
            .CountAsync(m => m.StatusCode == OrderSmsCodes.MessageStatuses.Sent && m.SentDate >= todayStart, cancellationToken);
        var failedCount = await messages
            .CountAsync(m => m.StatusCode == OrderSmsCodes.MessageStatuses.Failed && m.CreatedDate >= failedSince, cancellationToken);
        var waitingCount = await messages
            .CountAsync(m => m.StatusCode == OrderSmsCodes.MessageStatuses.WaitingTracking, cancellationToken);

        return new OrderSmsStatusResponse(
            warnings.Count == 0,
            isEnabled,
            isSourceReady,
            isSmsReady,
            isJobEnabled,
            activeTemplateCount,
            unmappedCargoCount,
            state?.LastRunDate,
            state?.LastRunStatus switch
            {
                OrderSmsCodes.SyncStatuses.Succeeded => "succeeded",
                OrderSmsCodes.SyncStatuses.Failed => "failed",
                _ => null,
            },
            state?.LastErrorMessage,
            state?.LastSyncedDate,
            sentTodayCount,
            failedCount,
            waitingCount,
            warnings);
    }

    private async Task<OrderSmsSettingsResponse> BuildResponseAsync(Guid companyId, OrderSmsSetting? setting, CancellationToken cancellationToken)
    {
        var sourceOptions = await referenceRepository.GetExtensionOptionsAsync(
            companyId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes, cancellationToken);
        var smsOptions = await referenceRepository.GetExtensionOptionsAsync(
            companyId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All, cancellationToken);
        var addableSources = await referenceRepository.GetAddableExtensionsAsync(
            companyId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes, cancellationToken);
        var addableSmsTerminals = await referenceRepository.GetAddableExtensionsAsync(
            companyId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All, cancellationToken);

        return new OrderSmsSettingsResponse(
            setting?.IsEnabled ?? false,
            setting?.SourceCompanyExtensionId,
            setting?.SmsCompanyExtensionId,
            setting?.ActivatedDate,
            sourceOptions,
            smsOptions,
            addableSources,
            addableSmsTerminals);
    }

    /// <summary>Eklenti şirketin mi, istenen kategoride ve modülün desteklediği kodda mı; istenirse şirkette açık mı.</summary>
    private async Task<bool> IsValidExtensionAsync(
        Guid companyId,
        Guid companyExtensionId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
        bool requireUsable,
        CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetCompanyExtensionAsync(companyExtensionId, cancellationToken);
        return extension is not null
               && extension.CompanyId == companyId
               && string.Equals(extension.CategoryCode, categoryCode, StringComparison.OrdinalIgnoreCase)
               && supportedCodes.Contains(OrderSmsProviderCode.Normalize(extension.Code))
               && (!requireUsable || extension.IsUsable);
    }

    /// <summary>Durum ekranı için eklentinin hazır olup olmadığını söyler; değilse nedenini uyarılara ekler.</summary>
    private async Task<bool> CheckExtensionAsync(
        Guid companyId,
        Guid? companyExtensionId,
        string categoryCode,
        IReadOnlyCollection<string> supportedCodes,
        string missingWarning,
        string label,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        if (companyExtensionId is not { } id)
        {
            warnings.Add(missingWarning);
            return false;
        }

        var extension = await referenceRepository.GetCompanyExtensionAsync(id, cancellationToken);
        if (extension is null
            || extension.CompanyId != companyId
            || !string.Equals(extension.CategoryCode, categoryCode, StringComparison.OrdinalIgnoreCase)
            || !supportedCodes.Contains(OrderSmsProviderCode.Normalize(extension.Code)))
        {
            warnings.Add($"Seçili {label} artık kullanılamıyor; ayarlardan yeniden seçin.");
            return false;
        }

        if (!extension.IsUsable)
        {
            warnings.Add($"Seçili {label} ({extension.Name}) şirkette kapalı; Eklentiler ekranından açılmalıdır.");
            return false;
        }

        return true;
    }

    /// <summary>Arka plan işi açık mı; iş henüz kaydedilmediyse (uygulama ilk açılış) kapalı sayılır.</summary>
    private async Task<bool> IsJobEnabledAsync(CancellationToken cancellationToken)
    {
        try
        {
            var job = await backgroundJobService.GetByCodeAsync(BackgroundJobCodes.OrderSmsDispatch, cancellationToken);
            return job.IsEnabled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "E-Ticaret SMS: arka plan işinin durumu okunamadı.");
            return false;
        }
    }
}
