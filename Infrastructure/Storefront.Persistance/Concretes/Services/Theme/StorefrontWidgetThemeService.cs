using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Storefront.Application.DTOs.Widget;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Theme;

/// <inheritdoc />
public sealed partial class StorefrontWidgetThemeService(
    IStorefrontRepository<StorefrontWidgetTheme> themeRepository,
    IStorefrontRepository<StorefrontWidget> widgetRepository,
    IMemoryCache cache) : IStorefrontWidgetThemeService
{
    private const int MaxNameLength = 60;
    private const int MaxDescriptionLength = 200;
    /// <summary>Config'le her sitede tarayıcıya gider; büyük tema sayfanın açılışını yavaşlatır.</summary>
    private const int MaxCssLength = 60_000;
    private const string CacheKey = "storefront:widget-themes";
    /// <summary>Tek sunucuda kayıtta silinir; süre yalnız elle (SQL) yapılan değişiklik için.</summary>
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private static readonly StorefrontWidgetThemeRuntime ClassicFallback = new(
        StorefrontCodes.WidgetThemes.Classic, string.Empty, StorefrontCodes.WidgetSendIcons.Send, HasNewChat: false, DarkSurface: null,
        ShowsFeaturedProducts: false);

    /// <inheritdoc />
    public async Task<List<StorefrontWidgetThemeResponse>> GetListAsync(CancellationToken cancellationToken = default)
    {
        var themes = await OrderedQuery(tracking: false).ToListAsync(cancellationToken);
        var usage = await CountUsageAsync(cancellationToken);
        return themes.Select(t => ToResponse(t, usage.GetValueOrDefault(t.Code))).ToList();
    }

    /// <inheritdoc />
    public async Task<StorefrontWidgetThemeResponse> SaveAsync(SaveStorefrontWidgetThemeRequest request, CancellationToken cancellationToken = default)
    {
        var name = (request.Name ?? string.Empty).Trim();
        if (name.Length is 0 or > MaxNameLength)
            throw StorefrontErrors.WidgetThemeNameInvalid(MaxNameLength);
        var description = NullIfEmpty(request.Description);
        if (description is { Length: > MaxDescriptionLength })
            throw StorefrontErrors.WidgetThemeDescriptionTooLong(MaxDescriptionLength);
        var accentColor = NormalizeColor(request.AccentColor);
        var darkSurface = NormalizeColor(request.DarkSurface);
        var sendIcon = string.IsNullOrWhiteSpace(request.SendIcon) ? StorefrontCodes.WidgetSendIcons.Send : request.SendIcon.Trim().ToLowerInvariant();
        if (!StorefrontCodes.WidgetSendIcons.All.Contains(sendIcon))
            throw StorefrontErrors.WidgetThemeSendIconInvalid;
        var css = (request.Css ?? string.Empty).Trim();
        if (css.Length > MaxCssLength)
            throw StorefrontErrors.WidgetThemeCssTooLong(MaxCssLength);
        if (ImportRegex().IsMatch(css))
            throw StorefrontErrors.WidgetThemeCssImport;

        var now = DateTime.UtcNow;
        StorefrontWidgetTheme theme;
        if (request.Id is Guid id)
        {
            theme = await themeRepository.GetWhere(t => t.Id == id).FirstOrDefaultAsync(cancellationToken)
                ?? throw StorefrontErrors.WidgetThemeNotFound;
        }
        else
        {
            var code = (request.Code ?? string.Empty).Trim().ToLowerInvariant();
            if (!CodeRegex().IsMatch(code))
                throw StorefrontErrors.WidgetThemeCodeInvalid;
            if (await themeRepository.GetWhere(t => t.Code == code, tracking: false).AnyAsync(cancellationToken))
                throw StorefrontErrors.WidgetThemeCodeTaken;
            var lastOrder = await themeRepository.GetAll(tracking: false).Select(t => (int?)t.OrderIndex).MaxAsync(cancellationToken) ?? 0;
            theme = new StorefrontWidgetTheme { Id = Guid.NewGuid(), Code = code, OrderIndex = lastOrder + 1, CreatedDate = now };
            await themeRepository.AddAsync(theme);
        }

        var isDefault = theme.Code == StorefrontCodes.WidgetThemes.Classic;
        if (isDefault && !request.IsActive)
            throw StorefrontErrors.WidgetThemeDefaultLocked;

        theme.Name = name;
        theme.Description = description;
        theme.AccentColor = accentColor;
        theme.Css = css;
        theme.SendIcon = sendIcon;
        theme.HasNewChat = request.HasNewChat;
        theme.DarkSurface = darkSurface;
        theme.ShowsFeaturedProducts = request.ShowsFeaturedProducts;
        if (request.OrderIndex is int order)
            theme.OrderIndex = Math.Max(1, order);
        theme.IsActive = request.IsActive;
        theme.UpdatedDate = now;

        await themeRepository.SaveChangesAsync();
        cache.Remove(CacheKey);
        var usage = await widgetRepository.GetWhere(w => w.ThemeCode == theme.Code, tracking: false).CountAsync(cancellationToken);
        return ToResponse(theme, usage);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var theme = await themeRepository.GetWhere(t => t.Id == id).FirstOrDefaultAsync(cancellationToken)
            ?? throw StorefrontErrors.WidgetThemeNotFound;
        if (theme.Code == StorefrontCodes.WidgetThemes.Classic)
            throw StorefrontErrors.WidgetThemeDefaultLocked;
        var usage = await widgetRepository.GetWhere(w => w.ThemeCode == theme.Code, tracking: false).CountAsync(cancellationToken);
        if (usage > 0)
            throw StorefrontErrors.WidgetThemeInUse(usage);

        themeRepository.Remove(theme);
        await themeRepository.SaveChangesAsync();
        cache.Remove(CacheKey);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontWidgetThemeOptionResponse>> GetOptionsAsync(string? currentCode, CancellationToken cancellationToken = default)
        => (await GetCachedAsync(cancellationToken))
            .Where(t => t.IsActive || t.Code == currentCode)
            .Select(t => new StorefrontWidgetThemeOptionResponse(t.Code, t.Name, t.Description, t.AccentColor, t.DarkSurface is not null, t.IsActive))
            .ToList();

    /// <inheritdoc />
    public async Task<bool> IsSelectableAsync(string code, CancellationToken cancellationToken = default)
        => (await GetCachedAsync(cancellationToken)).Any(t => t.Code == code && t.IsActive);

    /// <inheritdoc />
    public async Task<StorefrontWidgetThemeRuntime> GetForWidgetAsync(string? code, CancellationToken cancellationToken = default)
    {
        var theme = (await GetCachedAsync(cancellationToken)).FirstOrDefault(t => t.Code == code);
        return theme is null
            ? ClassicFallback
            : new StorefrontWidgetThemeRuntime(theme.Code, theme.Css, theme.SendIcon, theme.HasNewChat, theme.DarkSurface, theme.ShowsFeaturedProducts);
    }

    /// <summary>Config her sayfa açılışında okunur: temalar bellekten verilir.</summary>
    private async Task<IReadOnlyList<StorefrontWidgetTheme>> GetCachedAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<StorefrontWidgetTheme>? themes) && themes is not null)
            return themes;
        themes = await OrderedQuery(tracking: false).ToListAsync(cancellationToken);
        cache.Set(CacheKey, themes, CacheDuration);
        return themes;
    }

    private IQueryable<StorefrontWidgetTheme> OrderedQuery(bool tracking)
        => themeRepository.GetAll(tracking).OrderBy(t => t.OrderIndex).ThenBy(t => t.Name);

    private async Task<Dictionary<string, int>> CountUsageAsync(CancellationToken cancellationToken)
        => await widgetRepository.GetAll(tracking: false)
            .GroupBy(w => w.ThemeCode)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Code, x => x.Count, cancellationToken);

    private static StorefrontWidgetThemeResponse ToResponse(StorefrontWidgetTheme t, int usageCount) => new(
        t.Id, t.Code, t.Name, t.Description, t.AccentColor, t.Css, t.SendIcon, t.HasNewChat, t.DarkSurface, t.ShowsFeaturedProducts,
        t.OrderIndex, t.IsActive, t.Code == StorefrontCodes.WidgetThemes.Classic, usageCount, t.CreatedDate, t.UpdatedDate);

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeColor(string? value)
    {
        var color = NullIfEmpty(value)?.ToLowerInvariant();
        if (color is not null && !ColorRegex().IsMatch(color))
            throw StorefrontErrors.WidgetThemeColorInvalid;
        return color;
    }

    [GeneratedRegex(StorefrontCodes.WidgetThemes.CodePattern)]
    private static partial Regex CodeRegex();

    [GeneratedRegex("^#[0-9a-f]{6}$")]
    private static partial Regex ColorRegex();

    [GeneratedRegex(@"@import\b", RegexOptions.IgnoreCase)]
    private static partial Regex ImportRegex();
}
