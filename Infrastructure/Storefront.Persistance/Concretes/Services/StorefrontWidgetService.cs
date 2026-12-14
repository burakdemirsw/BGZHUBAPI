using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public partial class StorefrontWidgetService(
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IStorefrontReferenceRepository referenceRepository,
    IStorefrontCatalogService catalogService,
    IStorefrontShortcutService shortcutService,
    StorefrontOrderGatewayResolver gatewayResolver) : IStorefrontWidgetService
{
    private const int MaxTitleLength = 100;
    private const int MaxWelcomeMessageLength = 500;
    private const int MaxLauncherTextLength = 80;
    private const int MaxBankTransferInfoLength = 1000;
    private const int MaxAllowedDomainsLength = 1000;
    private const int MaxPrivacyNoticeUrlLength = 500;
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
        var sources = (await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken))
            .Select(s => gatewayResolver.Find(s.Code) is { } gateway ? s with { CanOrder = true, DefaultOrderSource = gateway.DefaultOrderSource } : s)
            .ToList();
        var catalog = widget is null ? null : await catalogService.GetStatusAsync(userId, cancellationToken);

        var orderTrackingUrl = widget is null ? null : await shortcutService.GetOrderTrackingUrlAsync(widget, cancellationToken);

        var smsTerminals = (await GetSmsTerminalsAsync(companyId, cancellationToken))
            .Select(t => new StorefrontSmsTerminalResponse(t.CompanyExtensionId, t.Name, t.IsEnabled))
            .ToList();

        return new StorefrontWidgetPageResponse(widget is null ? null : ToResponse(widget), sources, catalog, orderTrackingUrl, smsTerminals);
    }

    private Task<List<StorefrontSourceOptionResponse>> GetSmsTerminalsAsync(Guid companyId, CancellationToken cancellationToken)
        => referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SmsProviders.All, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid userId, Guid companyExtensionId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var source = (await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken))
            .FirstOrDefault(s => s.CompanyExtensionId == companyExtensionId && s.IsEnabled)
            ?? throw StorefrontErrors.SourceExtensionInvalid;
        var gateway = gatewayResolver.Find(source.Code) ?? throw StorefrontErrors.OrderGatewayNotSupported(source.Code);

        return await gateway.GetOrderSourcesAsync(companyId, cancellationToken);
    }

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
        if (themeCode is not null && !StorefrontCodes.WidgetThemes.All.Contains(themeCode))
            throw StorefrontErrors.WidgetThemeInvalid;
        if (launcherStyle is not null && !StorefrontCodes.LauncherStyles.All.Contains(launcherStyle))
            throw StorefrontErrors.LauncherStyleInvalid;
        if (request.OrderCancelMode is not null && !StorefrontCodes.OrderCancelModes.All.Contains(request.OrderCancelMode))
            throw StorefrontErrors.OrderCancelModeInvalid;
        if (request.OrderCancelLimit is not null && !StorefrontCodes.OrderCancelLimits.All.Contains(request.OrderCancelLimit))
            throw StorefrontErrors.OrderCancelLimitInvalid;
        if (request.MaxAiCostPerChat is < MinAiCostLimit or > MaxAiCostLimit)
            throw StorefrontErrors.MaxAiCostPerChatInvalid(MaxAiCostLimit);
        if (request.CriticalStock is < 0 or > MaxCriticalStock)
            throw StorefrontErrors.CriticalStockInvalid(MaxCriticalStock);
        if (request.TransferReminderHours is < MinTransferReminderHours or > MaxTransferReminderHours)
            throw StorefrontErrors.TransferReminderHoursInvalid(MinTransferReminderHours, MaxTransferReminderHours);
        if (request.CartReminderHours is < MinCartReminderHours or > MaxCartReminderHours)
            throw StorefrontErrors.CartReminderHoursInvalid(MinCartReminderHours, MaxCartReminderHours);

        var privacyNoticeUrl = NormalizePrivacyNoticeUrl(request.PrivacyNoticeUrl);
        var orderSourceName = NormalizeOrderSourceName(request.OrderSourceName);

        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken);
        if (!sources.Any(s => s.CompanyExtensionId == request.CompanyExtensionId && s.IsEnabled))
            throw StorefrontErrors.SourceExtensionInvalid;
        var needsAlertTerminal = NeedsAlertTerminal(request);
        if (needsAlertTerminal
            && !(await GetSmsTerminalsAsync(companyId, cancellationToken))
                .Any(t => t.CompanyExtensionId == request.StockAlertSmsCompanyExtensionId && t.IsEnabled))
            throw StorefrontErrors.StockAlertSmsTerminalRequired;
        if (request.IsOrderStatusEnabled == true
            && !(await GetSmsTerminalsAsync(companyId, cancellationToken))
                .Any(t => t.CompanyExtensionId == request.OrderStatusSmsCompanyExtensionId && t.IsEnabled))
            throw StorefrontErrors.OrderStatusSmsTerminalRequired;

        var now = DateTime.UtcNow;
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken);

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

        // Birlikte alınan ürünler siteye özeldir; site değişince yeniden çıkarılır.
        if (widget.CompanyExtensionId != request.CompanyExtensionId)
            widget.ProductPairsDate = null;
        widget.CompanyExtensionId = request.CompanyExtensionId;
        widget.AllowedDomains = string.Join(',', domains);
        widget.Position = position;
        widget.Title = Truncate(title, MaxTitleLength)!;
        widget.WelcomeMessage = Truncate(request.WelcomeMessage?.Trim(), MaxWelcomeMessageLength);
        widget.LauncherText = Truncate(request.LauncherText?.Trim(), MaxLauncherTextLength);
        widget.IsLauncherTextEnabled = request.IsLauncherTextEnabled ?? widget.IsLauncherTextEnabled;
        widget.AccentColor = accentColor;
        widget.ThemeCode = themeCode ?? widget.ThemeCode;
        widget.LauncherStyle = launcherStyle ?? widget.LauncherStyle;
        widget.IsPhoneVerificationEnabled = request.IsPhoneVerificationEnabled;
        widget.IsPhoneRequiredBeforeChat = request.IsPhoneRequiredBeforeChat ?? widget.IsPhoneRequiredBeforeChat;
        if (request.PrivacyNoticeUrl is not null)
            widget.PrivacyNoticeUrl = privacyNoticeUrl;
        widget.BankTransferInfo = Truncate(request.BankTransferInfo?.Trim(), MaxBankTransferInfoLength);
        widget.ShippingCompanyExternalId = request.ShippingCompanyExternalId is > 0 ? request.ShippingCompanyExternalId : null;
        if (request.OrderSourceName is not null)
            widget.OrderSourceName = orderSourceName;
        if (request.WorkingHours is { } workingHours)
            StorefrontWorkingHours.Apply(widget, workingHours);
        StorefrontWorkingHours.ApplyVisibility(widget, request.VisibilityMode);
        if (request.Shortcuts is { } shortcuts)
            shortcutService.Apply(widget, shortcuts);
        if (request.PageTeasers is { } pageTeasers)
            StorefrontPageTeasers.Apply(widget, pageTeasers);
        widget.MaxAiCostPerChat = request.MaxAiCostPerChat is { } maxCost ? Math.Round(maxCost, 2) : null;
        widget.CriticalStock = request.CriticalStock ?? widget.CriticalStock;
        widget.IsStockAlertEnabled = request.IsStockAlertEnabled ?? widget.IsStockAlertEnabled;
        widget.IsPriceAlertEnabled = request.IsPriceAlertEnabled ?? widget.IsPriceAlertEnabled;
        widget.IsTransferFollowUpEnabled = request.IsTransferFollowUpEnabled ?? widget.IsTransferFollowUpEnabled;
        widget.IsTransferSmsEnabled = request.IsTransferSmsEnabled ?? widget.IsTransferSmsEnabled;
        widget.TransferReminderHours = request.TransferReminderHours ?? widget.TransferReminderHours;
        widget.IsCartReminderEnabled = request.IsCartReminderEnabled ?? widget.IsCartReminderEnabled;
        widget.CartReminderHours = request.CartReminderHours ?? widget.CartReminderHours;
        widget.IsProductPairingEnabled = request.IsProductPairingEnabled ?? widget.IsProductPairingEnabled;
        widget.IsSizeFinderEnabled = request.IsSizeFinderEnabled ?? widget.IsSizeFinderEnabled;
        widget.IsOperatorRequestEnabled = request.IsOperatorRequestEnabled ?? widget.IsOperatorRequestEnabled;
        // SMS gönderen özellikler kapatılınca seçim silinmez; yeniden açılınca hazır gelir.
        if (needsAlertTerminal)
            widget.StockAlertSmsCompanyExtensionId = request.StockAlertSmsCompanyExtensionId;

        if (request.IsOrderStatusEnabled is { } isOrderStatusEnabled)
        {
            widget.IsOrderStatusEnabled = isOrderStatusEnabled;
            if (isOrderStatusEnabled)
                widget.OrderStatusSmsCompanyExtensionId = request.OrderStatusSmsCompanyExtensionId;
        }

        widget.IsOrderCancelEnabled = request.IsOrderCancelEnabled ?? widget.IsOrderCancelEnabled;
        widget.OrderCancelMode = request.OrderCancelMode ?? widget.OrderCancelMode;
        widget.OrderCancelLimit = request.OrderCancelLimit ?? widget.OrderCancelLimit;

        widget.IsActive = request.IsActive;
        widget.LastUpdatedUserId = userId;
        widget.UpdatedDate = now;

        await widgetRepository.SaveChangesAsync();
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

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;

    /// <summary>İstekte haber SMS'i gönderen bir özellik açık mı; hepsi aynı terminali kullanır.</summary>
    private static bool NeedsAlertTerminal(SaveStorefrontWidgetRequest request)
        => request.IsStockAlertEnabled == true
            || request.IsPriceAlertEnabled == true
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

    /// <summary>Ziyaretçi bu adrese yönlendirilir; yalnız https kabul edilir. Boşsa null döner (bağlantı gösterilmez).</summary>
    private static string? NormalizePrivacyNoticeUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
               && url.AbsoluteUri.Length <= MaxPrivacyNoticeUrlLength
            ? url.AbsoluteUri
            : throw StorefrontErrors.PrivacyNoticeUrlInvalid(MaxPrivacyNoticeUrlLength);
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
        w.IsSizeFinderEnabled,
        w.IsOperatorRequestEnabled,
        w.IsOrderCancelEnabled,
        w.OrderCancelMode,
        w.OrderCancelLimit,
        w.OrderSourceName,
        w.IsCartReminderEnabled,
        w.CartReminderHours,
        w.IsProductPairingEnabled,
        w.ProductPairsDate,
        w.ProductPairsOrderCount,
        StorefrontPageTeasers.GetSettings(w));

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();
}
