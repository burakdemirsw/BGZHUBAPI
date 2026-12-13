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
    private const decimal MinAiCostLimit = 0.01m;
    private const decimal MaxAiCostLimit = 10000m;
    private const int MaxCriticalStock = 1000;

    /// <inheritdoc />
    public async Task<StorefrontWidgetPageResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var widget = await widgetRepository
            .GetWhere(w => w.CompanyId == companyId, tracking: false)
            .FirstOrDefaultAsync(cancellationToken);
        var sources = (await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken))
            .Select(s => s with { CanOrder = gatewayResolver.CanOrder(s.Code) })
            .ToList();
        var catalog = widget is null ? null : await catalogService.GetStatusAsync(userId, cancellationToken);

        var orderTrackingUrl = widget is null ? null : await shortcutService.GetOrderTrackingUrlAsync(widget, cancellationToken);

        return new StorefrontWidgetPageResponse(widget is null ? null : ToResponse(widget), sources, catalog, orderTrackingUrl);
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
        if (request.MaxAiCostPerChat is < MinAiCostLimit or > MaxAiCostLimit)
            throw StorefrontErrors.MaxAiCostPerChatInvalid(MaxAiCostLimit);
        if (request.CriticalStock is < 0 or > MaxCriticalStock)
            throw StorefrontErrors.CriticalStockInvalid(MaxCriticalStock);

        var privacyNoticeUrl = NormalizePrivacyNoticeUrl(request.PrivacyNoticeUrl);

        var sources = await referenceRepository.GetSourceExtensionsAsync(companyId, StorefrontCodes.SourceProviders.Supported, cancellationToken);
        if (!sources.Any(s => s.CompanyExtensionId == request.CompanyExtensionId && s.IsEnabled))
            throw StorefrontErrors.SourceExtensionInvalid;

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
        if (request.WorkingHours is { } workingHours)
            StorefrontWorkingHours.Apply(widget, workingHours);
        StorefrontWorkingHours.ApplyVisibility(widget, request.VisibilityMode);
        if (request.Shortcuts is { } shortcuts)
            shortcutService.Apply(widget, shortcuts);
        widget.MaxAiCostPerChat = request.MaxAiCostPerChat is { } maxCost ? Math.Round(maxCost, 2) : null;
        widget.CriticalStock = request.CriticalStock ?? widget.CriticalStock;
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
        w.LauncherStyle);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();
}
