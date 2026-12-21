using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Webhook;
using Extension.Domain.Entities;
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
    IOrderSmsRepository<OrderSmsWebhookEvent> webhookEventRepository,
    IEnumerable<IOrderSmsOrderSource> sources,
    IExtensionWebhookService webhookService,
    ILogger<OrderSmsSettingService> logger) : IOrderSmsSettingService
{
    /// <summary>Başarısız sayısı bu kadar gün geriye bakar (panel kartı).</summary>
    private const int FailedLookbackDays = 7;

    /// <summary>E-Ticaret SMS'in dinlediği bildirimler: değişen ve yeni sipariş.</summary>
    private static readonly IReadOnlyCollection<string> WebhookResources =
        [ExtensionWebhookCodes.Resources.Order, ExtensionWebhookCodes.Resources.OrderCreated];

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

        if (request.LookbackHours is { } lookback
            && (lookback < OrderSmsCodes.Lookback.MinHours || lookback > OrderSmsCodes.Lookback.MaxHours))
            throw OrderSmsErrors.LookbackInvalid(OrderSmsCodes.Lookback.MinHours, OrderSmsCodes.Lookback.MaxHours);

        var quietStart = ParseTime(request.QuietHoursStart);
        var quietEnd = ParseTime(request.QuietHoursEnd);

        // Kapatırken eklentinin şirkette kapanmış olması engel değildir; açarken ikisi de kullanılabilir olmalıdır.
        if (request.SourceCompanyExtensionId is { } sourceId
            && !await IsValidExtensionAsync(companyId, sourceId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes, request.IsEnabled, cancellationToken))
            throw OrderSmsErrors.SourceExtensionInvalid;

        if (request.SmsCompanyExtensionId is { } smsId
            && !await IsValidExtensionAsync(companyId, smsId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All, request.IsEnabled, cancellationToken))
            throw OrderSmsErrors.SmsExtensionInvalid;

        var now = DateTime.UtcNow;
        var setting = await GetOrAddSettingAsync(companyId, userId, now, cancellationToken);

        setting.IsQuietHoursEnabled = request.IsQuietHoursEnabled ?? setting.IsQuietHoursEnabled;
        setting.QuietHoursStart = quietStart ?? setting.QuietHoursStart;
        setting.QuietHoursEnd = quietEnd ?? setting.QuietHoursEnd;
        // Başlangıcı ve bitişi aynı aralık bütün günü kapsar; SMS hiç gitmezdi.
        if (setting.QuietHoursStart == setting.QuietHoursEnd)
            throw OrderSmsErrors.QuietHoursInvalid;

        // Kapalıdan açığa geçişte ya da site değişince gönderim o andan başlar: önceki siparişlere toplu SMS gitmez.
        var sourceChanged = setting.SourceCompanyExtensionId != request.SourceCompanyExtensionId;
        if (request.IsEnabled && (!setting.IsEnabled || sourceChanged))
            setting.ActivatedDate = now;

        // Adresleri siteye bizim kaydettiğimiz sitelerde (ikas, Shopify) bildirim adresleri açarken ya da site değişince siteye kaydedilir;
        // kaydedilemezse ayar da kaydedilmez (SMS hiç gitmezdi). Açıkken kayıt yoksa (yarım kalmış kurulum) yeniden denenir.
        if (request.IsEnabled && request.SourceCompanyExtensionId is { } subscribeSourceId)
            await SubscribeWebhookAsync(companyId, subscribeSourceId, !setting.IsEnabled || sourceChanged, cancellationToken);

        setting.IsEnabled = request.IsEnabled;
        setting.SourceCompanyExtensionId = request.SourceCompanyExtensionId;
        setting.SmsCompanyExtensionId = request.SmsCompanyExtensionId;
        setting.LookbackHours = request.LookbackHours ?? setting.LookbackHours;
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;

        await settingRepository.SaveChangesAsync();
        logger.LogInformation(
            "E-Ticaret SMS ayarı kaydedildi. CompanyId={CompanyId}, IsEnabled={IsEnabled}, LookbackHours={LookbackHours}, QuietHours={QuietHours}, UserId={UserId}",
            companyId, setting.IsEnabled, setting.LookbackHours,
            setting.IsQuietHoursEnabled ? $"{FormatTime(setting.QuietHoursStart)}-{FormatTime(setting.QuietHoursEnd)}" : null, userId);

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
            warnings.Add("Uygulama kapalı; siparişler için SMS gönderilmiyor.");

        var isSourceReady = await CheckExtensionAsync(
            companyId, setting?.SourceCompanyExtensionId, OrderSmsCodes.ExtensionCategories.Website, supportedSourceCodes,
            "E-ticaret sitesi seçilmedi.", "e-ticaret sitesi", warnings, cancellationToken);

        var isSmsReady = await CheckExtensionAsync(
            companyId, setting?.SmsCompanyExtensionId, OrderSmsCodes.ExtensionCategories.SmsTerminal, OrderSmsCodes.SmsProviders.All,
            "SMS terminali seçilmedi.", "SMS terminali", warnings, cancellationToken);

        // SMS sitenin bildirimiyle (webhook) gider: bildirim bilgileri oluşturulmadıysa hiçbir siparişe SMS gitmez.
        var (isWebhookConfigured, isWebhookAutoRegistered) = setting?.SourceCompanyExtensionId is { } webhookExtensionId
            ? await GetWebhookStateAsync(webhookExtensionId, cancellationToken)
            : (false, false);
        if (isSourceReady && !isWebhookConfigured)
            warnings.Add(isWebhookAutoRegistered
                ? "Seçili e-ticaret sitesine bildirim (webhook) adresleri kaydedilmedi; SMS'ler sitenin bildirimiyle gider. Ayarları yeniden kaydedin, adresler siteye kendiliğinden kaydedilir."
                : "Seçili e-ticaret sitesinin bildirimi (webhook) bağlanmadı; SMS'ler sitenin bildirimiyle gider. Ayarlar ekranındaki bildirim kartından bağlayın.");

        // Metinler siteye bağlıdır: yalnız seçili sitenin açık metinleri sayılır.
        var selectedSourceId = setting?.SourceCompanyExtensionId;
        var activeTemplateCount = selectedSourceId is null
            ? 0
            : await templateRepository
                .GetWhere(t => t.CompanyId == companyId && t.SourceCompanyExtensionId == selectedSourceId && t.IsActive, tracking: false)
                .CountAsync(cancellationToken);
        if (activeTemplateCount == 0)
            warnings.Add("Hiçbir sipariş durumu için SMS açık değil; Ayarlar ekranının SMS Metinleri bölümünden en az bir durumu açın.");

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

        var heldCount = await messages
            .CountAsync(m => m.StatusCode == OrderSmsCodes.MessageStatuses.Held, cancellationToken);

        // Bildirim bilgisi seçili site için: site değişince eski sitenin bildirimleri sayılmaz.
        DateTime? lastWebhookDate = null;
        var webhookTodayCount = 0;
        if (selectedSourceId is { } webhookSourceId)
        {
            var events = webhookEventRepository.GetWhere(e => e.SourceCompanyExtensionId == webhookSourceId, tracking: false);
            lastWebhookDate = await events.MaxAsync(e => (DateTime?)e.CreatedDate, cancellationToken);
            webhookTodayCount = await events.CountAsync(e => e.CreatedDate >= todayStart, cancellationToken);
        }

        return new OrderSmsStatusResponse(
            warnings.Count == 0,
            isEnabled,
            isSourceReady,
            isSmsReady,
            isWebhookConfigured,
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
            setting?.LookbackHours ?? OrderSmsCodes.Lookback.DefaultHours,
            lastWebhookDate,
            webhookTodayCount,
            warnings,
            heldCount,
            OrderSmsTime.QuietEndUtc(setting is { IsQuietHoursEnabled: true }
                ? new OrderSmsQuietHours(setting.QuietHoursStart, setting.QuietHoursEnd)
                : null));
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
            setting?.LookbackHours ?? OrderSmsCodes.Lookback.DefaultHours,
            sourceOptions,
            smsOptions,
            addableSources,
            addableSmsTerminals,
            setting?.IsQuietHoursEnabled ?? false,
            FormatTime(setting?.QuietHoursStart ?? OrderSmsCodes.QuietHours.DefaultStart),
            FormatTime(setting?.QuietHoursEnd ?? OrderSmsCodes.QuietHours.DefaultEnd));
    }

    /// <summary>Verilmemiş saat null döner (kayıtlı değer korunur); yazılışı bozuksa hata.</summary>
    private static TimeOnly? ParseTime(string? value)
    {
        if (value is null)
            return null;
        return TimeOnly.TryParseExact(value, OrderSmsCodes.QuietHours.TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw OrderSmsErrors.QuietHoursInvalid;
    }

    private static string FormatTime(TimeOnly time)
        => time.ToString(OrderSmsCodes.QuietHours.TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Şirketin ayarı (izlenir); yoksa kapalı olarak eklenir, kaydetme çağırana kalır.</summary>
    private async Task<OrderSmsSetting> GetOrAddSettingAsync(Guid companyId, Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken);
        if (setting is not null)
            return setting;

        setting = new OrderSmsSetting
        {
            Id = Guid.NewGuid(),
            CompanyId = companyId,
            CreatedUserId = userId,
            CreatedDate = now,
        };
        await settingRepository.AddAsync(setting);
        return setting;
    }

    /// <summary>
    /// Adresleri siteye bizim kaydettiğimiz sitelerde (ikas, Shopify) sipariş bildirimi adreslerini siteye kaydeder; <paramref name="force"/>
    /// değilse yalnız kaydı yoksa. Başka sitelerde (Ticimax) adresi firma sitenin panelinden girer, bir şey yapılmaz. Bağlantı testi
    /// geçmemiş site atlanır: sipariş okunamaz, test geçince yapılan ilk kayıtta yazılır.
    /// </summary>
    private async Task SubscribeWebhookAsync(Guid companyId, Guid sourceId, bool force, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetCompanyExtensionAsync(sourceId, cancellationToken);
        if (extension is null || !extension.IsConnectionReady || !IsAutoRegistered(extension.Code))
            return;
        if (!force && await referenceRepository.HasWebhookTokenAsync(sourceId, cancellationToken))
            return;

        await webhookService.SubscribeAsync(companyId, sourceId, WebhookResources, cancellationToken);
    }

    /// <summary>Sitenin bildirimi bağlı mı; adresleri biz mi kaydediyoruz (ikas, Shopify: kullanıcı adı / şifre yok, kayıt yeter).</summary>
    private async Task<(bool IsConfigured, bool IsAutoRegistered)> GetWebhookStateAsync(Guid sourceId, CancellationToken cancellationToken)
    {
        var extension = await referenceRepository.GetCompanyExtensionAsync(sourceId, cancellationToken);
        var isAutoRegistered = extension is not null && IsAutoRegistered(extension.Code);
        var isConfigured = isAutoRegistered
            ? await referenceRepository.HasWebhookTokenAsync(sourceId, cancellationToken)
            : await referenceRepository.IsWebhookConfiguredAsync(sourceId, cancellationToken);
        return (isConfigured, isAutoRegistered);
    }

    private static bool IsAutoRegistered(string? code)
        => ExtensionWebhookCodes.AutoRegisteredProviders.Contains(OrderSmsProviderCode.Normalize(code));

    /// <summary>Eklenti şirketin mi, istenen kategoride ve uygulamanın desteklediği kodda mı; istenirse şirkette açık mı.</summary>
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

        // Testi geçmeyen bağlantıdan veri alınmaz (MarketplaceCredentialProvider); sipariş okunamadan SMS gitmez.
        if (!extension.IsConnectionReady)
        {
            var reason = extension.IsConnectionTestPassed == false ? "bağlantı testi başarısız" : "bağlantısı test edilmedi";
            warnings.Add($"Seçili {label} ({extension.Name}): {reason}; Kurulum Sihirbazı'ndan ya da Eklenti Ayarları'ndan test edin.");
            return false;
        }

        return true;
    }
}
