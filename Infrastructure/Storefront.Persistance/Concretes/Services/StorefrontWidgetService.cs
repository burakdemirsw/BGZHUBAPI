using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.Delivery;
using Storefront.Persistance.Concretes.Services.OperatorRequest;
using Storefront.Persistance.Concretes.Services.OrderStatus;
using OrderVerifyMethods = Domain.Enums.OrderVerifyMethods;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public partial class StorefrontWidgetService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontCatalogService catalogService,
    IStorefrontShortcutService shortcutService,
    IStorefrontCouponPanelService couponService,
    IStorefrontChatPhotoService photoService,
    IStorefrontVoiceService voiceService,
    IStorefrontTryOnService tryOnService,
    IStorefrontReturnService returnService,
    IStorefrontPaymentMethodService paymentMethodService,
    StorefrontSourceFeatures sourceFeatures,
    StorefrontOrderGatewayResolver gatewayResolver,
    StorefrontOwnSite ownSite,
    IAppSetupService appSetupService,
    IStorefrontWidgetThemeService themeService) : IStorefrontWidgetService
{
    private const int MaxTitleLength = 100;
    private const int MaxWelcomeMessageLength = 500;
    private const int MaxLauncherTextLength = 80;
    private const int MaxBankTransferInfoLength = 1000;
    private const int MaxAllowedDomainsLength = 1000;
    private const int MaxPrivacyNoticeUrlLength = 500;
    private const int MaxLogoUrlLength = 500;
    private const int MaxSubtitleLength = 40;
    private const int MaxPoweredByUrlLength = 500;
    private const int MinLauncherDelaySeconds = 1;
    private const int MaxLauncherDelaySeconds = 300;
    private const int MaxOrderSourceNameLength = 50;
    private const decimal MinAiCostLimit = 0.01m;
    private const decimal MaxAiCostLimit = 10000m;
    private const int MaxCriticalStock = 1000;
    private const int MinTransferReminderHours = 1;
    private const int MaxTransferReminderHours = 168;
    private const int MinCartReminderHours = 1;
    private const int MaxCartReminderHours = 72;

    /// <inheritdoc />
    public async Task<StorefrontWidgetPageResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        var sources = new List<StorefrontSourceOptionResponse>();
        foreach (var source in await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken))
            sources.Add(await DescribeSourceAsync(userId, companyId, source, cancellationToken));
        if (await ownSite.FindNewOptionAsync(sources, cancellationToken) is { } newOption)
            sources.Add(sourceFeatures.Describe(newOption));
        // Ürünleri okunmayan sitede ürün listesinin durumu yoktur.
        var hasCatalog = sources.Any(s => s.CompanyExtensionId == widget?.CompanyExtensionId && s.HasCatalog);
        var catalog = hasCatalog ? await catalogService.GetStatusAsync(userId, cancellationToken) : null;

        var orderTrackingUrl = widget is null ? null : await shortcutService.GetOrderTrackingUrlAsync(widget, cancellationToken);

        var smsTerminals = (await GetSmsTerminalsAsync(companyId, cancellationToken))
            .Select(t => new StorefrontSmsTerminalResponse(t.CompanyExtensionId, t.Name, t.IsEnabled))
            .ToList();

        return new StorefrontWidgetPageResponse(
            widget is null ? null : ToResponse(widget), sources, catalog, orderTrackingUrl, smsTerminals,
            photoService.IsEnabled, await voiceService.IsTranscriptionEnabledAsync(cancellationToken), await DescribePlatformsAsync(cancellationToken),
            StorefrontCodes.PoweredBy.DefaultUrl,
            await tryOnService.IsAvailableAsync(cancellationToken),
            widget is null ? 0 : await tryOnService.CountTodayAsync(companyId, cancellationToken),
            await themeService.GetOptionsAsync(widget?.ThemeCode ?? StorefrontCodes.WidgetThemes.Classic, cancellationToken));
    }

    /// <summary>Asistanın bağlanabildiği altyapılar, Eklenti Tanımları'ndaki logolarıyla (panel ayarın yanındaki altyapı adında gösterir).</summary>
    private async Task<IReadOnlyList<StorefrontPlatformResponse>> DescribePlatformsAsync(CancellationToken cancellationToken)
    {
        var photos = await referenceRepository.GetExtensionPhotosAsync(StorefrontCodes.SourceProviders.Supported, cancellationToken);
        return sourceFeatures.DescribePlatforms()
            .Select(p => p with { PhotoUrl = photos.GetValueOrDefault(p.Code) })
            .ToList();
    }

    /// <summary>Sitede çalışan ayarlar ve başka bir tanıma bağlı ayarların eksiği; panel eksiği olan ayarı açtırmaz.</summary>
    private async Task<StorefrontSourceOptionResponse> DescribeSourceAsync(
        Guid userId, Guid companyId, StorefrontSourceOptionResponse source, CancellationToken cancellationToken)
        => sourceFeatures.Describe(source) with
        {
            OrderReturnBlock = await returnService.FindBlockAsync(userId, companyId, source.CompanyExtensionId, cancellationToken),
            IsBankTransferOffered = await IsBankTransferOfferedAsync(companyId, source.CompanyExtensionId, cancellationToken),
        };

    private async Task<bool> IsBankTransferOfferedAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
        => (await paymentMethodService.GetEnabledAsync(companyId, companyExtensionId, cancellationToken))
            .Any(m => m.Code == StorefrontCodes.PaymentMethods.BankTransfer);

    private Task<List<StorefrontSourceOptionResponse>> GetSmsTerminalsAsync(Guid companyId, CancellationToken cancellationToken)
        => referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SmsProviders.All, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var source = await GetSourceAsync(companyId, companyExtensionId, cancellationToken);
        var gateway = gatewayResolver.Find(source.Code) ?? throw StorefrontErrors.OrderGatewayNotSupported(source.Code);

        return await gateway.GetOrderSourcesAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontCancelStatusNameResponse>> GetOrderCancelStatusNamesAsync(
        Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var source = await GetSourceAsync(companyId, companyExtensionId, cancellationToken);
        if (gatewayResolver.Find(source.Code) is not IStorefrontOrderCancelGateway gateway)
            return [];

        return (await gateway.GetCancelStatusSiteNamesAsync(companyId, cancellationToken))
            .Select(name => new StorefrontCancelStatusNameResponse(name.Key, name.Value))
            .ToList();
    }

    private async Task<StorefrontSourceOptionResponse> GetSourceAsync(Guid companyId, Guid companyExtensionId, CancellationToken cancellationToken)
        => (await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken))
            .FirstOrDefault(s => s.CompanyExtensionId == companyExtensionId && s.IsEnabled)
            ?? throw StorefrontErrors.SourceExtensionInvalid;

    /// <inheritdoc />
    public async Task<StorefrontWidgetResponse> SaveAsync(Guid userId, SaveStorefrontWidgetRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var domains = NormalizeDomains(request.AllowedDomains);
        var title = request.Title?.Trim() ?? string.Empty;
        var position = request.Position?.Trim().ToLowerInvariant() ?? string.Empty;
        var accentColor = string.IsNullOrWhiteSpace(request.AccentColor) ? null : request.AccentColor.Trim();
        var themeCode = string.IsNullOrWhiteSpace(request.ThemeCode) ? null : request.ThemeCode.Trim().ToLowerInvariant();
        var launcherStyle = string.IsNullOrWhiteSpace(request.LauncherStyle) ? null : request.LauncherStyle.Trim().ToLowerInvariant();

        if (title.Length == 0)
            throw StorefrontErrors.WidgetTitleRequired;
        if (position is not (StorefrontCodes.WidgetPositions.Right or StorefrontCodes.WidgetPositions.Left))
            throw StorefrontErrors.WidgetPositionInvalid;
        if (accentColor is not null && !HexColorRegex().IsMatch(accentColor))
            throw StorefrontErrors.WidgetColorInvalid;
        if (launcherStyle is not null && !StorefrontCodes.LauncherStyles.All.Contains(launcherStyle))
            throw StorefrontErrors.LauncherStyleInvalid;
        if (request.OrderCancelMode is not null && !StorefrontCodes.OrderCancelModes.All.Contains(request.OrderCancelMode))
            throw StorefrontErrors.OrderCancelModeInvalid;
        if (request.AssistantMode is not null && !StorefrontCodes.AssistantModes.All.Contains(request.AssistantMode))
            throw StorefrontErrors.AssistantModeInvalid;
        if (request.MaxAiCostPerChat is < MinAiCostLimit or > MaxAiCostLimit)
            throw StorefrontErrors.MaxAiCostPerChatInvalid(MaxAiCostLimit);
        if (request.CriticalStock is < 0 or > MaxCriticalStock)
            throw StorefrontErrors.CriticalStockInvalid(MaxCriticalStock);
        if (request.TransferReminderHours is < MinTransferReminderHours or > MaxTransferReminderHours)
            throw StorefrontErrors.TransferReminderHoursInvalid(MinTransferReminderHours, MaxTransferReminderHours);
        if (request.CartReminderHours is < MinCartReminderHours or > MaxCartReminderHours)
            throw StorefrontErrors.CartReminderHoursInvalid(MinCartReminderHours, MaxCartReminderHours);
        if (request.LauncherDelaySeconds is < MinLauncherDelaySeconds or > MaxLauncherDelaySeconds)
            throw StorefrontErrors.LauncherDelayInvalid(MinLauncherDelaySeconds, MaxLauncherDelaySeconds);

        var privacyNoticeUrl = NormalizeHttpsUrl(request.PrivacyNoticeUrl, MaxPrivacyNoticeUrlLength, StorefrontErrors.PrivacyNoticeUrlInvalid);
        var logoUrl = NormalizeHttpsUrl(request.LogoUrl, MaxLogoUrlLength, StorefrontErrors.LogoUrlInvalid);
        var poweredByUrl = NormalizeHttpsUrl(request.PoweredByUrl, MaxPoweredByUrlLength, StorefrontErrors.PoweredByUrlInvalid);
        var messageFooter = StorefrontMessageFooterRules.Normalize(request.MessageFooter);
        var orderSourceName = NormalizeOrderSourceName(request.OrderSourceName);

        // "Kendi Sitem" seçeneğinin eklenti satırı ilk kayıtta açılır.
        if (request.CompanyExtensionId == Guid.Empty)
            request = request with { CompanyExtensionId = await ownSite.EnsureAsync(companyId, cancellationToken) };
        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken);
        var source = sources.FirstOrDefault(s => s.CompanyExtensionId == request.CompanyExtensionId && s.IsEnabled)
            ?? throw StorefrontErrors.SourceExtensionInvalid;
        // Sipariş durumu yalnız siparişi okunabilen sitede sorulur; iptal ve iade / değişim talebi de o kartın içindedir.
        var canTrackOrders = StorefrontSourceFeatures.CanTrackOrders(source.Code);
        if (!canTrackOrders && request.IsOrderStatusEnabled == true)
            throw StorefrontErrors.OrderStatusNotSupported(StorefrontCodes.SourceProviders.NameOf(source.Code));
        var now = DateTime.UtcNow;
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken);

        // Haber yalnız e-postayla gidiyorsa SMS terminali istenmez; sepet / havale SMS'i açıksa yine istenir.
        var productAlertChannel = request.ProductAlertChannel is null
            ? StorefrontProductAlertChannels.Normalize(widget?.ProductAlertChannel) ?? StorefrontProductAlertChannels.Sms
            : StorefrontProductAlertChannels.Normalize(request.ProductAlertChannel) ?? throw StorefrontErrors.ProductAlertChannelInvalid;
        var needsAlertTerminal = NeedsAlertTerminal(request, productAlertChannel);
        if (needsAlertTerminal
            && !(await GetSmsTerminalsAsync(companyId, cancellationToken))
                .Any(t => t.CompanyExtensionId == request.StockAlertSmsCompanyExtensionId && t.IsEnabled))
            throw StorefrontErrors.StockAlertSmsTerminalRequired;

        // Telefon numarasıyla doğrulamada SMS gönderilmez; terminal yalnız SMS yolu açıkken zorunludur.
        var orderVerifyMethod = request.OrderStatusVerifyMethod is null
            ? widget?.OrderStatusVerifyMethod ?? OrderVerifyMethods.Sms
            : OrderVerifyMethods.Normalize(request.OrderStatusVerifyMethod) ?? throw StorefrontErrors.OrderVerifyMethodInvalid;
        var needsOrderStatusTerminal = request.IsOrderStatusEnabled == true && OrderVerifyMethods.AllowsSms(orderVerifyMethod);
        if (needsOrderStatusTerminal
            && !(await GetSmsTerminalsAsync(companyId, cancellationToken))
                .Any(t => t.CompanyExtensionId == request.OrderStatusSmsCompanyExtensionId && t.IsEnabled))
            throw StorefrontErrors.OrderStatusSmsTerminalRequired;

        // Onay kutusu metnin bağlantısını taşır; adres yokken müşteri neyi onayladığını göremez.
        var isPrivacyConsentRequired = request.IsPrivacyConsentRequired ?? widget?.IsPrivacyConsentRequired ?? false;
        if (isPrivacyConsentRequired && (request.PrivacyNoticeUrl is not null ? privacyNoticeUrl : widget?.PrivacyNoticeUrl) is null)
            throw StorefrontErrors.PrivacyConsentNeedsNotice;

        // Yalnız açılırken (ya da site değişince) denetlenir: lisans sonradan bitse de diğer ayarlar kaydedilebilir. İade ve
        // değişim talebi aynı uygulamaya düşer; ikisinin şartı da aynıdır.
        var sameSite = widget?.CompanyExtensionId == request.CompanyExtensionId ? widget : null;
        if ((request.IsOrderReturnEnabled == true && sameSite is not { IsOrderReturnEnabled: true })
            || (request.IsOrderExchangeEnabled == true && sameSite is not { IsOrderExchangeEnabled: true }))
            await returnService.EnsureCanEnableAsync(userId, companyId, request.CompanyExtensionId, cancellationToken);
        var cancelSetting = await ResolveOrderCancelAsync(companyId, sameSite, source.Code, request, cancellationToken);
        var isOrderEnabled = await ResolveOrderEnabledAsync(companyId, widget, source, request.IsOrderEnabled, cancellationToken);
        // Aynı nedenle yalnız açılırken: SMS eklentisi ya da havale sonradan kapatılsa da diğer ayarlar kaydedilebilir.
        if (request.IsPhoneVerificationEnabled && widget is not { IsPhoneVerificationEnabled: true }
            && !(await GetSmsTerminalsAsync(companyId, cancellationToken)).Any(t => t.IsEnabled))
            throw StorefrontErrors.PhoneVerificationSmsRequired;
        if (isOrderEnabled && request.IsTransferFollowUpEnabled == true
            && (widget is not { IsTransferFollowUpEnabled: true } || widget.CompanyExtensionId != request.CompanyExtensionId)
            && !await IsBankTransferOfferedAsync(companyId, request.CompanyExtensionId, cancellationToken))
            throw StorefrontErrors.TransferFollowUpMethodRequired;

        if (widget is null)
        {
            widget = new StorefrontWidget
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                PublicKey = StorefrontTokens.NewPublicKey(),
                CreatedUserId = userId,
                CreatedDate = now,
            };
            await widgetRepository.AddAsync(widget);
        }

        if (request.Coupon is { } coupon)
            await couponService.ApplyAsync(widget, request.CompanyExtensionId, coupon, cancellationToken);
        // Birlikte alınan ürünler siteye özeldir; site değişince yeniden çıkarılır.
        if (widget.CompanyExtensionId != request.CompanyExtensionId)
            widget.ProductPairsDate = null;
        widget.CompanyExtensionId = request.CompanyExtensionId;
        widget.AssistantMode = request.AssistantMode ?? widget.AssistantMode;
        widget.IsLeadFormEnabled = request.IsLeadFormEnabled ?? widget.IsLeadFormEnabled;
        widget.IsComplaintRecordEnabled = request.IsComplaintRecordEnabled ?? widget.IsComplaintRecordEnabled;
        widget.IsOrderEnabled = isOrderEnabled;
        widget.AllowedDomains = string.Join(',', domains);
        widget.Position = position;
        widget.Title = Truncate(title, MaxTitleLength)!;
        widget.WelcomeMessage = Truncate(request.WelcomeMessage?.Trim(), MaxWelcomeMessageLength);
        widget.LauncherText = Truncate(request.LauncherText?.Trim(), MaxLauncherTextLength);
        widget.IsLauncherTextEnabled = request.IsLauncherTextEnabled ?? widget.IsLauncherTextEnabled;
        widget.AccentColor = accentColor;
        // Pasif yapılan tema onu seçmiş şirkette kalır; yeni seçilen tema aktif olmalı
        if (themeCode is not null && themeCode != widget.ThemeCode && !await themeService.IsSelectableAsync(themeCode, cancellationToken))
            throw StorefrontErrors.WidgetThemeInvalid;
        widget.ThemeCode = themeCode ?? widget.ThemeCode;
        widget.LauncherStyle = launcherStyle ?? widget.LauncherStyle;
        widget.LauncherDelaySeconds = request.LauncherDelaySeconds ?? widget.LauncherDelaySeconds;
        if (request.LogoUrl is not null)
            widget.LogoUrl = logoUrl;
        if (request.Subtitle is not null)
            widget.Subtitle = Truncate(request.Subtitle.Trim(), MaxSubtitleLength);
        widget.IsPoweredByEnabled = request.IsPoweredByEnabled ?? widget.IsPoweredByEnabled;
        if (request.PoweredByUrl is not null)
            widget.PoweredByUrl = poweredByUrl;
        if (request.MessageFooter is not null)
            widget.MessageFooter = messageFooter;
        widget.AddFooterToOperatorMessages = request.AddFooterToOperatorMessages ?? widget.AddFooterToOperatorMessages;
        if (request.ChatTools is { } chatTools)
            ApplyChatTools(widget, chatTools);
        widget.IsPhoneVerificationEnabled = request.IsPhoneVerificationEnabled;
        widget.IsPhoneRequiredBeforeChat = request.IsPhoneRequiredBeforeChat ?? widget.IsPhoneRequiredBeforeChat;
        widget.IsPhoneAskedAfterAnswer = !widget.IsPhoneRequiredBeforeChat && (request.IsPhoneAskedAfterAnswer ?? widget.IsPhoneAskedAfterAnswer);
        if (request.PrivacyNoticeUrl is not null)
            widget.PrivacyNoticeUrl = privacyNoticeUrl;
        widget.IsPrivacyConsentRequired = isPrivacyConsentRequired;
        widget.BankTransferInfo = Truncate(request.BankTransferInfo?.Trim(), MaxBankTransferInfoLength);
        widget.ShippingCompanyExternalId = request.ShippingCompanyExternalId is > 0 ? request.ShippingCompanyExternalId : null;
        if (request.Shipping is { } shipping)
            StorefrontShippingFeeRules.Apply(widget, shipping);
        if (request.OrderSourceName is not null)
            widget.OrderSourceName = orderSourceName;
        if (request.WorkingHours is { } workingHours)
            StorefrontWorkingHours.Apply(widget, workingHours);
        StorefrontWorkingHours.ApplyVisibility(widget, request.VisibilityMode);
        if (request.Shortcuts is { } shortcuts)
            shortcutService.Apply(widget, shortcuts);
        widget.IsTeaserShortcutsEnabled = request.IsTeaserShortcutsEnabled ?? widget.IsTeaserShortcutsEnabled;
        if (request.PageTeasers is { } pageTeasers)
            StorefrontPageTeasers.Apply(widget, pageTeasers);
        widget.MaxAiCostPerChat = request.MaxAiCostPerChat is { } maxCost ? Math.Round(maxCost, 2) : null;
        widget.CriticalStock = request.CriticalStock ?? widget.CriticalStock;
        widget.IsOutOfStockImageSearchEnabled = request.IsOutOfStockImageSearchEnabled ?? widget.IsOutOfStockImageSearchEnabled;
        widget.IsStockAlertEnabled = request.IsStockAlertEnabled ?? widget.IsStockAlertEnabled;
        widget.IsPriceAlertEnabled = request.IsPriceAlertEnabled ?? widget.IsPriceAlertEnabled;
        widget.ProductAlertChannel = productAlertChannel;
        widget.IsTransferFollowUpEnabled = request.IsTransferFollowUpEnabled ?? widget.IsTransferFollowUpEnabled;
        widget.IsTransferSmsEnabled = request.IsTransferSmsEnabled ?? widget.IsTransferSmsEnabled;
        widget.TransferReminderHours = request.TransferReminderHours ?? widget.TransferReminderHours;
        widget.IsCartReminderEnabled = request.IsCartReminderEnabled ?? widget.IsCartReminderEnabled;
        widget.CartReminderHours = request.CartReminderHours ?? widget.CartReminderHours;
        widget.IsAdvertSmsConsentAsked = request.IsAdvertSmsConsentAsked ?? widget.IsAdvertSmsConsentAsked;
        widget.IsProductPairingEnabled = request.IsProductPairingEnabled ?? widget.IsProductPairingEnabled;
        widget.IsCombinationEnabled = request.IsCombinationEnabled ?? widget.IsCombinationEnabled;
        widget.IsSizeAdviceEnabled = request.IsSizeAdviceEnabled ?? widget.IsSizeAdviceEnabled;
        widget.IsSizeFinderEnabled = request.IsSizeFinderEnabled ?? widget.IsSizeFinderEnabled;
        widget.IsSizeFinderInChat = request.IsSizeFinderInChat ?? widget.IsSizeFinderInChat;
        widget.IsSizeFinderContactRequired = request.IsSizeFinderContactRequired ?? widget.IsSizeFinderContactRequired;
        if (request.DeliveryEstimate is { } deliveryEstimate)
            StorefrontDeliveryEstimateRules.Apply(widget, deliveryEstimate);
        widget.IsCombinePageToolEnabled = request.IsCombinePageToolEnabled ?? widget.IsCombinePageToolEnabled;
        widget.IsStockAlertPageButtonEnabled = request.IsStockAlertPageButtonEnabled ?? widget.IsStockAlertPageButtonEnabled;
        widget.IsTryOnPageButtonEnabled = request.IsTryOnPageButtonEnabled ?? widget.IsTryOnPageButtonEnabled;
        widget.IsStockAlertContactRequired = request.IsStockAlertContactRequired ?? widget.IsStockAlertContactRequired;
        widget.IsCombineContactRequired = request.IsCombineContactRequired ?? widget.IsCombineContactRequired;
        widget.IsTryOnContactRequired = request.IsTryOnContactRequired ?? widget.IsTryOnContactRequired;
        widget.IsStockAlertInChat = request.IsStockAlertInChat ?? widget.IsStockAlertInChat;
        widget.IsCombineInChat = request.IsCombineInChat ?? widget.IsCombineInChat;
        widget.IsTryOnInChat = request.IsTryOnInChat ?? widget.IsTryOnInChat;
        widget.IsOperatorRequestEnabled = request.IsOperatorRequestEnabled ?? widget.IsOperatorRequestEnabled;
        if (request.OperatorWait is { } operatorWait)
            StorefrontOperatorWaitRules.Apply(widget, operatorWait);
        // SMS gönderen özellikler kapatılınca seçim silinmez; yeniden açılınca hazır gelir.
        if (needsAlertTerminal)
            widget.StockAlertSmsCompanyExtensionId = request.StockAlertSmsCompanyExtensionId;

        if (request.IsOrderStatusEnabled is { } isOrderStatusEnabled)
        {
            widget.IsOrderStatusEnabled = isOrderStatusEnabled;
            // Yalnız telefonla doğrulamada terminal seçilmeyebilir; seçim silinmez, SMS yolu açılınca hazır gelir.
            if (needsOrderStatusTerminal || (isOrderStatusEnabled && request.OrderStatusSmsCompanyExtensionId is not null))
                widget.OrderStatusSmsCompanyExtensionId = request.OrderStatusSmsCompanyExtensionId;
        }
        widget.OrderStatusVerifyMethod = orderVerifyMethod;

        // Site sorgulanamayan bir siteyle değiştiyse açık kalan sorgu kapanır; asistan müşteriye çalışmayan aracı sunmaz.
        if (!canTrackOrders)
            widget.IsOrderStatusEnabled = false;

        widget.IsOrderCancelEnabled = cancelSetting.IsEnabled;
        widget.OrderCancelMode = cancelSetting.Mode;
        widget.OrderCancelStatusCodes = cancelSetting.StatusCodes;
        // Sipariş Takip & İade'nin çalışmadığı siteye geçildiyse açık kalan iade / değişim kapanır.
        var canReturnOrder = OrderTrackingProviderCodes.IsSupported(source.Code);
        widget.IsOrderReturnEnabled = canReturnOrder && (request.IsOrderReturnEnabled ?? widget.IsOrderReturnEnabled);
        widget.IsOrderExchangeEnabled = canReturnOrder && (request.IsOrderExchangeEnabled ?? widget.IsOrderExchangeEnabled);

        // Kurulum sihirbazı yoktur; kurulum, asistan açılınca biter (maili bir kez gider)
        var isOpened = request.IsActive && !widget.IsActive;
        widget.IsActive = request.IsActive;
        widget.IsTestMode = request.IsTestMode ?? widget.IsTestMode;
        widget.LastUpdatedUserId = userId;
        widget.UpdatedDate = now;

        await widgetRepository.SaveChangesAsync();
        if (isOpened)
            await appSetupService.NotifyCompletedAsync(companyId, AppCodes.StorefrontAssistant, cancellationToken);
        return ToResponse(widget);
    }

    /// <inheritdoc />
    public async Task<StorefrontWidgetResponse> RegenerateKeyAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetNotFound;

        widget.PublicKey = StorefrontTokens.NewPublicKey();
        widget.LastUpdatedUserId = userId;
        widget.UpdatedDate = DateTime.UtcNow;

        await widgetRepository.SaveChangesAsync();
        return ToResponse(widget);
    }

    /// <summary>
    /// Sohbetten sipariş alınacak mı? Mağaza belirtmediyse kayıtlı ayar, yeni widget'ta ve site değişince platformun varsayılanıdır.
    /// Siteye sipariş yazılabildiği yalnız açılırken (ya da site değişince) denetlenir: izin sonradan kalksa da diğer ayarlar
    /// kaydedilebilir.
    /// </summary>
    private async Task<bool> ResolveOrderEnabledAsync(
        Guid companyId, StorefrontWidget? widget, StorefrontSourceOptionResponse source, bool? requested, CancellationToken cancellationToken)
    {
        if (gatewayResolver.Find(source.Code) is not { } gateway)
            return false;

        var current = widget is not null && widget.CompanyExtensionId == source.CompanyExtensionId ? widget : null;
        var isEnabled = requested ?? current?.IsOrderEnabled ?? gateway.IsEnabledByDefault;
        if (isEnabled && current is not { IsOrderEnabled: true })
        {
            var methods = await paymentMethodService.GetEnabledAsync(companyId, source.CompanyExtensionId, cancellationToken);
            await gateway.EnsureReadyAsync(companyId, methods, cancellationToken);
        }

        return isEnabled;
    }

    /// <summary>
    /// Sohbetten iptal ayarı. Verilmeyen alan korunur; durumlar siteye özeldir, site değişince platformun önerdiği durumlara döner.
    /// Bağlantının sipariş iptal etme izni yalnız hemen iptal açılırken denetlenir: izin sonradan kalksa da diğer ayarlar
    /// kaydedilebilir.
    /// </summary>
    private async Task<OrderCancelSetting> ResolveOrderCancelAsync(
        Guid companyId, StorefrontWidget? sameSite, string sourceCode, SaveStorefrontWidgetRequest request, CancellationToken cancellationToken)
    {
        var isEnabled = request.IsOrderCancelEnabled ?? sameSite?.IsOrderCancelEnabled ?? false;
        var mode = request.OrderCancelMode ?? sameSite?.OrderCancelMode ?? StorefrontCodes.OrderCancelModes.Cancel;
        if (gatewayResolver.Find(sourceCode) is not IStorefrontOrderCancelGateway gateway)
            return new OrderCancelSetting(false, mode, null);

        var statusCodes = request.OrderCancelStatusCodes is { } selected
            ? StorefrontCancelStatusRules.Normalize(selected, gateway.CancelStatuses)
            : sameSite?.OrderCancelStatusCodes;

        // İptal sipariş durumu kartındadır; durum sorgusu kapalıyken müşteriye sunulmaz, eksiği de aranmaz.
        var isOffered = isEnabled && (request.IsOrderStatusEnabled ?? sameSite?.IsOrderStatusEnabled ?? false);
        if (isOffered && request.OrderCancelStatusCodes is not null && statusCodes is null)
            throw StorefrontErrors.OrderCancelStatusRequired;

        var wasCancelling = sameSite is
            { IsOrderStatusEnabled: true, IsOrderCancelEnabled: true, OrderCancelMode: StorefrontCodes.OrderCancelModes.Cancel };
        if (isOffered && mode == StorefrontCodes.OrderCancelModes.Cancel && !wasCancelling)
            await gateway.EnsureCancelReadyAsync(companyId, cancellationToken);

        return new OrderCancelSetting(isEnabled, mode, statusCodes);
    }

    private sealed record OrderCancelSetting(bool IsEnabled, string Mode, string? StatusCodes);

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    /// <summary>
    /// İstekte haber SMS'i gönderen bir özellik açık mı; hepsi aynı terminali kullanır. Gelince / fiyat haberi yalnız SMS
    /// yolu açıkken (sms, both) terminal ister.
    /// </summary>
    private static bool NeedsAlertTerminal(SaveStorefrontWidgetRequest request, string productAlertChannel)
        => ((request.IsStockAlertEnabled == true || request.IsPriceAlertEnabled == true)
                && StorefrontProductAlertChannels.AllowsSms(productAlertChannel))
            || request.IsCartReminderEnabled == true
            || request is { IsTransferFollowUpEnabled: true, IsTransferSmsEnabled: true };

    /// <summary>Alan adlarını okunur biçime çevirir, tekrarları atar; en az bir geçerli alan adı ister.</summary>
    private static List<string> NormalizeDomains(IReadOnlyList<string>? values)
    {
        var domains = new List<string>();
        foreach (var value in values ?? [])
        {
            if (string.IsNullOrWhiteSpace(value))
                continue;

            var domain = StorefrontDomainRules.NormalizeDomain(value)
                ?? throw StorefrontErrors.WidgetDomainInvalid(value.Trim());
            if (!domains.Contains(domain))
                domains.Add(domain);
        }

        if (domains.Count == 0)
            throw StorefrontErrors.WidgetDomainRequired;
        if (string.Join(',', domains).Length > MaxAllowedDomainsLength)
            throw StorefrontErrors.WidgetDomainInvalid(domains[^1]);

        return domains;
    }

    private static void ApplyChatTools(StorefrontWidget widget, StorefrontChatToolSettings tools)
    {
        if (tools.TryOnDailyLimit is < StorefrontTryOnRules.MinDailyLimit or > StorefrontTryOnRules.MaxDailyLimit)
            throw StorefrontErrors.TryOnDailyLimitInvalid(StorefrontTryOnRules.MinDailyLimit, StorefrontTryOnRules.MaxDailyLimit);

        widget.IsPhotoEnabled = tools.IsPhotoEnabled;
        widget.IsVoiceEnabled = tools.IsVoiceEnabled;
        widget.IsRatingEnabled = tools.IsRatingEnabled;
        widget.IsFeedbackEnabled = tools.IsFeedbackEnabled;
        widget.IsTryOnEnabled = tools.IsTryOnEnabled;
        widget.TryOnDailyLimit = tools.TryOnDailyLimit;
        widget.IsTryOnPhotoRequired = tools.IsTryOnPhotoRequired;
    }

    /// <summary>Adres mağazanın sitesinde kullanılır (bağlantı, görsel); yalnız https kabul edilir. Boşsa null döner.</summary>
    private static string? NormalizeHttpsUrl(string? value, int maxLength, Func<int, Exception> invalid)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
               && url.AbsoluteUri.Length <= maxLength
            ? url.AbsoluteUri
            : throw invalid(maxLength);
    }

    /// <summary>Siparişin sitedeki kaynağı siteye aynen yazılır; boşsa null döner (platformun varsayılanı).</summary>
    private static string? NormalizeOrderSourceName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var name = value.Trim();
        return name.Length <= MaxOrderSourceNameLength && !name.Any(char.IsControl)
            ? name
            : throw StorefrontErrors.OrderSourceInvalid(MaxOrderSourceNameLength);
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? null : value.Length <= maxLength ? value : value[..maxLength];

    private StorefrontWidgetResponse ToResponse(StorefrontWidget w) => new(
        w.Id,
        w.CompanyExtensionId,
        w.PublicKey,
        StorefrontDomainRules.Split(w.AllowedDomains),
        w.Position,
        w.Title,
        w.WelcomeMessage,
        w.AccentColor,
        w.IsPhoneVerificationEnabled,
        w.BankTransferInfo,
        w.ShippingCompanyExternalId,
        w.IsActive,
        w.CreatedDate,
        w.UpdatedDate,
        w.IsPhoneRequiredBeforeChat,
        w.LauncherText,
        StorefrontWorkingHours.ToSettings(w),
        w.MaxAiCostPerChat,
        w.VisibilityMode,
        shortcutService.GetSettings(w),
        w.CriticalStock,
        w.IsLauncherTextEnabled,
        w.ThemeCode,
        w.PrivacyNoticeUrl,
        w.LauncherStyle,
        w.IsStockAlertEnabled,
        w.StockAlertSmsCompanyExtensionId,
        w.IsOrderStatusEnabled,
        w.OrderStatusSmsCompanyExtensionId,
        w.IsPriceAlertEnabled,
        w.IsTransferFollowUpEnabled,
        w.IsTransferSmsEnabled,
        w.TransferReminderHours,
        w.IsSizeAdviceEnabled,
        w.IsSizeFinderEnabled,
        w.IsSizeFinderInChat,
        w.IsSizeFinderContactRequired,
        w.IsOperatorRequestEnabled,
        w.IsOrderCancelEnabled,
        w.OrderCancelMode,
        StorefrontCancelStatusRules.Split(w.OrderCancelStatusCodes),
        w.OrderSourceName,
        w.IsCartReminderEnabled,
        w.CartReminderHours,
        w.IsAdvertSmsConsentAsked,
        w.IsProductPairingEnabled,
        w.ProductPairsDate,
        w.ProductPairsOrderCount,
        StorefrontPageTeasers.GetSettings(w),
        new StorefrontCouponSetting(w.IsCouponEnabled, w.CouponCode, w.CouponDiscountType, w.CouponMinCartTotal, w.IsCouponForUndecided),
        new StorefrontChatToolSettings(w.IsPhotoEnabled, w.IsVoiceEnabled, w.IsRatingEnabled, w.IsFeedbackEnabled, w.IsTryOnEnabled, w.TryOnDailyLimit, w.IsTryOnPhotoRequired),
        w.LogoUrl,
        w.Subtitle,
        w.LauncherDelaySeconds,
        w.IsOrderReturnEnabled,
        StorefrontOperatorWaitRules.ToSettings(w),
        w.IsOrderEnabled,
        w.IsPhoneAskedAfterAnswer,
        w.IsOrderExchangeEnabled,
        StorefrontShippingFeeRules.ToSettings(w),
        w.IsTeaserShortcutsEnabled,
        w.IsPoweredByEnabled,
        w.PoweredByUrl,
        w.MessageFooter,
        w.AddFooterToOperatorMessages,
        w.IsPrivacyConsentRequired,
        w.IsCombinationEnabled,
        w.AssistantMode,
        w.IsLeadFormEnabled,
        StorefrontDeliveryEstimateRules.GetSettings(w),
        w.IsCombinePageToolEnabled,
        w.IsStockAlertPageButtonEnabled,
        w.IsTryOnPageButtonEnabled,
        w.IsStockAlertContactRequired,
        w.IsCombineContactRequired,
        w.IsTryOnContactRequired,
        w.IsStockAlertInChat,
        w.IsCombineInChat,
        w.IsTryOnInChat,
        w.IsTestMode,
        w.IsComplaintRecordEnabled,
        OrderVerifyMethods.Normalize(w.OrderStatusVerifyMethod) ?? OrderVerifyMethods.Sms,
        StorefrontProductAlertChannels.Normalize(w.ProductAlertChannel) ?? StorefrontProductAlertChannels.Sms,
        IsOutOfStockImageSearchEnabled: w.IsOutOfStockImageSearchEnabled);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();
}
