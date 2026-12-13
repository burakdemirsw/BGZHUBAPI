using System;
using System.Collections.Generic;
using System.Linq;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>
/// Widget'ın çalışacağı alan adlarının okunması ve isteğin geldiği sitenin (Origin) bu listeyle karşılaştırılması.
/// </summary>
internal static class StorefrontDomainRules
{
    private const string WwwPrefix = "www.";

    /// <summary>
    /// "https://www.Ornek.com/urun" gibi bir yazımı "ornek.com"a çevirir; alan adı değilse null döner.
    /// </summary>
    public static string? NormalizeDomain(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var text = value.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.Dns)
            return null;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith(WwwPrefix, StringComparison.Ordinal))
            host = host[WwwPrefix.Length..];

        return host.Contains('.') && host.Length <= 253 ? host : null;
    }

    /// <summary>Kayıtlı virgüllü listeyi alan adlarına ayırır.</summary>
    public static IReadOnlyList<string> Split(string? allowedDomains)
        => string.IsNullOrWhiteSpace(allowedDomains)
            ? []
            : allowedDomains.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// İstek izinli bir siteden mi geliyor: Origin'in alan adı listedeki bir alan adı ya da onun alt alan adıdır
    /// (m.ornek.com → ornek.com), ya da istek panelin kendi adresinden (önizleme) gelir.
    /// Origin yoksa (tarayıcı dışı istek) kabul edilmez.
    /// </summary>
    public static bool IsOriginAllowed(string? origin, string? allowedDomains, IEnumerable<string> panelOrigins)
    {
        if (string.IsNullOrWhiteSpace(origin))
            return false;

        var trimmedOrigin = origin.Trim().TrimEnd('/');
        if (IsPanelOrigin(trimmedOrigin, panelOrigins))
            return true;

        var host = NormalizeDomain(trimmedOrigin);
        if (host is null)
            return false;

        return Split(allowedDomains).Any(domain =>
            host == domain || host.EndsWith("." + domain, StringComparison.Ordinal));
    }

    /// <summary>İstek panelin kendi adresinden mi ("Bu Sayfada Dene").</summary>
    public static bool IsPanelOrigin(string? origin, IEnumerable<string> panelOrigins)
        => !string.IsNullOrWhiteSpace(origin)
            && panelOrigins.Any(p => string.Equals(p.Trim().TrimEnd('/'), origin.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Ziyaretçinin bulunduğu sayfanın adresi. Yol tarayıcıdan geldiği için adres olarak çözülmez, her zaman mağazanın kendi
    /// alan adına yazılır ("/https://baska-site" başka siteye götürmez).
    /// </summary>
    public static string? PageUrl(string path, string? allowedDomains)
        => Split(allowedDomains).FirstOrDefault() is { } domain
            ? new UriBuilder(Uri.UriSchemeHttps, domain) { Path = path }.Uri.ToString()
            : null;

    /// <summary>
    /// Ürün / görsel adresini kartta açılabilir mutlak adrese çevirir: mutlak http(s) adres olduğu gibi kalır,
    /// "/urun-adi" gibi göreli adres widget'ın ilk izinli alan adına eklenir. Başka şema (javascript: vb.) ya da
    /// çözülemeyen değer null döner.
    /// </summary>
    public static string? ResolveSiteUrl(string? url, string? allowedDomains)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var text = url.Trim();
        if (text.StartsWith("//", StringComparison.Ordinal))
            text = "https:" + text;

        if (Uri.TryCreate(text, UriKind.Absolute, out var absolute))
            return absolute.Scheme is "http" or "https" ? absolute.ToString() : null;

        var domain = Split(allowedDomains).FirstOrDefault();
        if (domain is null)
            return null;

        return Uri.TryCreate(new Uri("https://" + domain), text.TrimStart('/'), out var resolved) ? resolved.ToString() : null;
    }
}
