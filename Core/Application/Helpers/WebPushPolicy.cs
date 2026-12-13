#nullable enable
using System;
using System.Linq;

namespace Application.Helpers;

/// <summary>
/// Cihazın verdiği bildirim adresi yalnız bilinen bildirim servislerinin olabilir: API bu adrese istek atar, başka bir
/// adrese (iç ağ dahil) istek attırılamaz.
/// </summary>
public static class WebPushPolicy
{
    public const int EndpointMaxLength = 1000;
    public const int TitleMaxLength = 120;
    public const int BodyMaxLength = 200;

    private static readonly string[] Hosts = ["fcm.googleapis.com", "web.push.apple.com"];
    private static readonly string[] HostSuffixes = [".push.apple.com", ".push.services.mozilla.com", ".notify.windows.com"];

    public static string Truncate(string value, int maxLength) =>
        value.Length > maxLength ? value[..(maxLength - 1)] + "…" : value;

    /// <summary>Bildirimin açtığı uygulama içi adres her zaman / ile başlar.</summary>
    public static string NormalizeUrl(string url) => url.StartsWith('/') ? url : "/" + url;

    public static bool IsAllowedEndpoint(string? endpoint) =>
        !string.IsNullOrWhiteSpace(endpoint)
        && endpoint.Length <= EndpointMaxLength
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && (Hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
            || HostSuffixes.Any(s => uri.Host.EndsWith(s, StringComparison.OrdinalIgnoreCase)));
}
