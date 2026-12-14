using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Sayfaya göre açılan balonların ayarı: okuma, doğrulama ve widget'a giden hâli. Sayfanın hangisi olduğuna widget bakar
/// (platforma göre değişir); yeni sayfa türü buraya ve widget'taki sayfa tanımlarına eklenir.
/// </summary>
public static class StorefrontPageTeasers
{
    private const int MaxTextLength = 80;
    private const int MinDelaySeconds = 3;
    private const int MaxDelaySeconds = 300;

    /// <summary>Hiç kaydedilmemiş ayar ve mağaza yazmadıysa kullanılan metinler; sırası ekrandaki sıradır.</summary>
    private static readonly IReadOnlyList<(StorefrontPageTeaserSetting Setting, string Text)> Defaults =
    [
        (new(StorefrontCodes.PageTeaserPages.Product, IsEnabled: false, Text: null, DelaySeconds: 15), "Bu ürünle ilgili sorunuz var mı?"),
        (new(StorefrontCodes.PageTeaserPages.Cart, IsEnabled: false, Text: null, DelaySeconds: 30), "Siparişinizi tamamlamanıza yardımcı olalım mı?"),
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Her sayfanın ayarı; kaydı olmayan sayfa kapalı döner.</summary>
    public static IReadOnlyList<StorefrontPageTeaserSetting> GetSettings(StorefrontWidget widget)
    {
        var saved = Read(widget.PageTeasersJson);
        return Defaults.Select(d => saved.FirstOrDefault(s => s.Page == d.Setting.Page) ?? d.Setting).ToList();
    }

    /// <summary>Ziyaretçiye gösterilecek balonlar.</summary>
    public static IReadOnlyList<StorefrontPageTeaserResponse> GetActive(StorefrontWidget widget)
        => GetSettings(widget)
            .Where(s => s.IsEnabled)
            .Select(s => new StorefrontPageTeaserResponse(s.Page, s.Text ?? Defaults.First(d => d.Setting.Page == s.Page).Text, s.DelaySeconds))
            .ToList();

    /// <summary>Ziyaretçinin bastığı balonun yazısı; balon kapalıysa ya da bilinmiyorsa null.</summary>
    public static string? FindText(StorefrontWidget widget, string? page)
        => string.IsNullOrEmpty(page) ? null : GetActive(widget).FirstOrDefault(t => t.Page == page)?.Text;

    /// <summary>Ayarı doğrulayıp yazar; istekte olmayan sayfanın kaydı korunur.</summary>
    public static void Apply(StorefrontWidget widget, IReadOnlyList<StorefrontPageTeaserSetting> settings)
    {
        var changes = settings.Select(Normalize).ToList();
        var merged = GetSettings(widget).Select(s => changes.LastOrDefault(c => c.Page == s.Page) ?? s).ToList();
        widget.PageTeasersJson = JsonSerializer.Serialize(merged, Json);
    }

    private static StorefrontPageTeaserSetting Normalize(StorefrontPageTeaserSetting setting)
    {
        var page = setting.Page?.Trim().ToLowerInvariant();
        if (page is null || !Defaults.Any(d => d.Setting.Page == page))
            throw StorefrontErrors.PageTeaserInvalid;
        if (setting.DelaySeconds is < MinDelaySeconds or > MaxDelaySeconds)
            throw StorefrontErrors.PageTeaserDelayInvalid(MinDelaySeconds, MaxDelaySeconds);

        var text = string.Join(' ', (setting.Text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > MaxTextLength)
            throw StorefrontErrors.PageTeaserTextTooLong(MaxTextLength);

        return new StorefrontPageTeaserSetting(page, setting.IsEnabled, text.Length == 0 ? null : text, setting.DelaySeconds);
    }

    /// <summary>Okunamayan kayıt balonları kapatır; sohbet çalışmaya devam eder.</summary>
    private static List<StorefrontPageTeaserSetting> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<StorefrontPageTeaserSetting>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
