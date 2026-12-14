using System;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SiteKnowledge;

/// <summary>Kullanıcının yazdığı site adresi ve sitenin içindeki adreslerin karşılaştırılması.</summary>
internal static class StorefrontSiteAddress
{
    private const int MaxLength = 500;
    private const string WwwPrefix = "www.";

    /// <summary>"ornek.com/iade" gibi bir yazımı açılabilir adrese çevirir; internet sitesi adresi değilse null.</summary>
    public static Uri? Parse(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length is 0 or > MaxLength)
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;

        return Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
            && StorefrontDomainRules.NormalizeDomain(text) is not null
                ? uri
                : null;
    }

    /// <summary>www'suz yazılan adresin www'li hâli; bazı siteler yalnız www ile açılır. Adres zaten www'liyse null.</summary>
    public static Uri? WithWww(Uri address)
        => address.Host.StartsWith(WwwPrefix, StringComparison.OrdinalIgnoreCase)
            ? null
            : new UriBuilder(address) { Host = WwwPrefix + address.Host }.Uri;

    public static bool IsSameSite(Uri first, Uri second)
        => string.Equals(WithoutWww(first), WithoutWww(second), StringComparison.OrdinalIgnoreCase);

    /// <summary>Sayfanın site içindeki anahtarı; http / https, www, büyük harf, sondaki "/" ve "#…" fark etmez.</summary>
    public static string PageKey(Uri address)
        => Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/').ToLowerInvariant() + address.Query.ToLowerInvariant();

    private static string WithoutWww(Uri address)
        => address.Host.StartsWith(WwwPrefix, StringComparison.OrdinalIgnoreCase) ? address.Host[WwwPrefix.Length..] : address.Host;
}
