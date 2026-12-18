using System.Globalization;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>Web Sitesi AI Asistanı'nın ürün kartı → kanalın görselli kartı (ad, fiyat yazısı, görsel, "Sitede aç" bağlantısı).</summary>
internal static class SocialAssistantCards
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static SocialProductCard From(StorefrontProductCard card, SocialAssistantTurn turn)
        => From(card, turn.Setting.IsSalesTrackingEnabled, turn.State.ChannelCode);

    /// <summary>Cevap dışında giden kart (tahmini görselin altındaki ürün): satış takibi ayarı ve kanal ayrıca verilir.</summary>
    public static SocialProductCard From(StorefrontProductCard card, bool isSalesTrackingEnabled, string channelCode)
        => new(card.Name, PriceText(card), card.ImageUrl, SocialAssistantSalesTracking.Tag(card.ProductUrl, isSalesTrackingEnabled, channelCode));

    /// <summary>"1.299,90 TL" (indirimdeyse "1.299,90 TL (1.599,90 TL yerine)"); stokta yoksa "Tükendi" eklenir.</summary>
    private static string PriceText(StorefrontProductCard card)
    {
        var currency = card.CurrencyCode is "TRY" or "TL" ? "TL" : card.CurrencyCode;
        var price = $"{card.Price.ToString("N2", Turkish)} {currency}";
        if (card.ListPrice is { } list && list > card.Price)
            price += $" ({list.ToString("N2", Turkish)} {currency} yerine)";
        return card.IsInStock ? price : $"{price} · Tükendi";
    }
}

/// <summary>
/// Satış takibi: ayar açıksa ürün bağlantılarına kaynak kodları eklenir (utm_source=instagram, utm_medium=social_assistant); sitenin
/// analitiği Instagram'dan gelen satışı bununla ayırır. Bağlantı açılmazsa (adres okunamazsa) olduğu gibi kalır.
/// </summary>
internal static class SocialAssistantSalesTracking
{
    public const string Medium = "social_assistant";

    public static string? Tag(string? url, SocialAssistantTurn turn)
        => Tag(url, turn.Setting.IsSalesTrackingEnabled, turn.State.ChannelCode);

    public static string? Tag(string? url, bool isEnabled, string channelCode)
    {
        if (!isEnabled || string.IsNullOrWhiteSpace(url)
            || !System.Uri.TryCreate(url, System.UriKind.Absolute, out var uri) || uri.Query.Contains("utm_source=", System.StringComparison.OrdinalIgnoreCase))
            return url;

        var separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
        var source = System.Uri.EscapeDataString(channelCode);
        var fragment = uri.Fragment;
        var withoutFragment = fragment.Length == 0 ? uri.AbsoluteUri : uri.AbsoluteUri[..^fragment.Length];
        return $"{withoutFragment}{separator}utm_source={source}&utm_medium={Medium}&utm_campaign=ai_dm{fragment}";
    }
}
