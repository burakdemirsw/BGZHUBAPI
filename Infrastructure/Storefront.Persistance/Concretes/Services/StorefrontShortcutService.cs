using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Services;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontShortcutService(
    IStorefrontReferenceRepository referenceRepository,
    IOrderTrackingSiteSelectionService siteSelectionService,
    IOptions<StorefrontChatOptions> options,
    ILogger<StorefrontShortcutService> logger) : IStorefrontShortcutService
{
    private const int MaxShortcuts = 6;
    /// <summary>Düğmenin çevresindeki yelpaze okunur kalsın, telefonda balon ekranı kaplamasın.</summary>
    private const int MaxLauncherShortcuts = 4;
    /// <summary>Telefonda başlıktaki sohbet adı okunur kalsın.</summary>
    private const int MaxHeaderShortcuts = 2;
    private const int MaxLabelLength = 60;
    private const int MaxUrlLength = 500;
    private const int MaxMessageLength = 200;
    private const int MaxHintLength = 200;

    private static readonly JsonSerializerOptions ShortcutJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Ayar hiç kaydedilmemişse: sipariş takibi her mağazanın ilk ihtiyacıdır.</summary>
    private static readonly IReadOnlyList<StorefrontShortcutSetting> Defaults =
        [new(StorefrontCodes.ShortcutTypes.OrderTracking, "Siparişim nerede?", IsShownInLauncher: true)];

    /// <inheritdoc />
    public IReadOnlyList<StorefrontShortcutSetting> GetSettings(StorefrontWidget widget)
    {
        // null: hiç kaydedilmedi; "[]": firma bütün yönlendirmeleri kaldırdı.
        if (widget.ShortcutsJson is null)
            return Defaults;

        try
        {
            return JsonSerializer.Deserialize<List<StorefrontShortcutSetting>>(widget.ShortcutsJson, ShortcutJson) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Storefront yönlendirme ayarı okunamadı. Widget={WidgetId}", widget.Id);
            return [];
        }
    }

    /// <inheritdoc />
    public void Apply(StorefrontWidget widget, IReadOnlyList<StorefrontShortcutSetting> settings)
    {
        if (settings.Count > MaxShortcuts)
            throw StorefrontErrors.ShortcutLimitExceeded(MaxShortcuts);

        var normalized = settings.Select(Normalize).ToList();
        if (normalized.Count(IsOrderTracking) > 1)
            throw StorefrontErrors.ShortcutOrderTrackingRepeated;
        if (normalized.Count(s => s.IsShownInLauncher) > MaxLauncherShortcuts)
            throw StorefrontErrors.ShortcutLauncherLimitExceeded(MaxLauncherShortcuts);
        if (normalized.Count(s => s.IsShownInHeader) > MaxHeaderShortcuts)
            throw StorefrontErrors.ShortcutHeaderLimitExceeded(MaxHeaderShortcuts);

        widget.ShortcutsJson = JsonSerializer.Serialize(normalized, ShortcutJson);
    }

    /// <inheritdoc />
    public async Task<string?> GetOrderTrackingUrlAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
    {
        var extension = await referenceRepository.GetEnabledExtensionAsync(widget.CompanyExtensionId, cancellationToken);
        if (extension is null || !OrderTrackingProviderCodes.Supported.Contains(OrderTrackingProviderCodes.Normalize(extension.Code)))
            return null;

        var selection = await siteSelectionService.GetAsync(widget.CompanyId, cancellationToken);
        return selection.Includes(extension.Code)
            ? $"{options.Value.ClientBaseUrl.TrimEnd('/')}/order-tracking/{widget.CompanyId}/{extension.Id}"
            : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontShortcutResponse>> GetButtonsAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
    {
        var settings = GetSettings(widget);
        var orderTrackingUrl = settings.Any(IsOrderTracking) ? await GetOrderTrackingUrlAsync(widget, cancellationToken) : null;

        return settings
            .Where(s => !IsOrderTracking(s) || orderTrackingUrl is not null)
            .Select(s => new StorefrontShortcutResponse(s.Type, s.Label, IsOrderTracking(s) ? orderTrackingUrl : s.Url, s.Message, s.IsShownInLauncher, s.IsPopup,
                s.IsShownInHeader, s.IsShownInChat))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontShortcutSetting>> GetAssistantLinksAsync(StorefrontWidget widget, CancellationToken cancellationToken = default)
    {
        var settings = GetSettings(widget);
        var links = settings.Where(s => s.Type == StorefrontCodes.ShortcutTypes.Link).ToList();
        if (await GetOrderTrackingUrlAsync(widget, cancellationToken) is { } url)
            links.Insert(0, (settings.FirstOrDefault(IsOrderTracking) ?? Defaults[0]) with { Url = url });

        return links;
    }

    private static bool IsOrderTracking(StorefrontShortcutSetting setting) => setting.Type == StorefrontCodes.ShortcutTypes.OrderTracking;

    /// <summary>Metinleri kırpar, türün kullanmadığı alanları boşaltır; eksik ya da geçersiz yönlendirmede hata fırlatır.</summary>
    private static StorefrontShortcutSetting Normalize(StorefrontShortcutSetting setting)
    {
        var type = setting.Type?.Trim().ToLowerInvariant();
        var label = setting.Label?.Trim() ?? string.Empty;
        if (label.Length is 0 or > MaxLabelLength)
            throw StorefrontErrors.ShortcutLabelInvalid(MaxLabelLength);

        return type switch
        {
            StorefrontCodes.ShortcutTypes.OrderTracking => new(type, label, IsShownInLauncher: setting.IsShownInLauncher, IsPopup: setting.IsPopup,
                IsShownInHeader: setting.IsShownInHeader, IsShownInChat: setting.IsShownInChat),
            StorefrontCodes.ShortcutTypes.Link => new(type, label, Url: RequireUrl(setting.Url, label),
                AssistantHint: OptionalHint(setting.AssistantHint), IsShownInLauncher: setting.IsShownInLauncher, IsPopup: setting.IsPopup,
                IsShownInHeader: setting.IsShownInHeader, IsShownInChat: setting.IsShownInChat),
            StorefrontCodes.ShortcutTypes.Message => new(type, label, Message: RequireMessage(setting.Message, label),
                IsShownInLauncher: setting.IsShownInLauncher, IsShownInHeader: setting.IsShownInHeader, IsShownInChat: setting.IsShownInChat),
            _ => throw StorefrontErrors.ShortcutTypeInvalid,
        };
    }

    /// <summary>Müşteri bu adrese yönlendirilir; yalnız https kabul edilir.</summary>
    private static string RequireUrl(string? value, string label)
        => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps && url.AbsoluteUri.Length <= MaxUrlLength
            ? url.AbsoluteUri
            : throw StorefrontErrors.ShortcutUrlInvalid(label);

    private static string RequireMessage(string? value, string label)
        => value?.Trim() is { Length: > 0 and <= MaxMessageLength } message
            ? message
            : throw StorefrontErrors.ShortcutMessageInvalid(label, MaxMessageLength);

    private static string? OptionalHint(string? value)
        => value?.Trim() is not { Length: > 0 } hint ? null : hint.Length <= MaxHintLength ? hint : hint[..MaxHintLength];
}
