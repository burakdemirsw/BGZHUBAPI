using System;
using System.Text.RegularExpressions;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Engelli hesapların kullanıcı adı: "@magazam", "magazam" ya da profil bağlantısı ("instagram.com/magazam") yazılabilir; "@" olmadan,
/// küçük harfle saklanır. Instagram kullanıcı adı harf, rakam, nokta ve alt çizgiden oluşur (en çok 30 karakter).
/// </summary>
internal static partial class SocialAssistantUsernames
{
    public static string? Normalize(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
            return null;

        if (text.Contains('/'))
        {
            var withScheme = text.Contains("://", StringComparison.Ordinal) ? text : "https://" + text;
            if (!Uri.TryCreate(withScheme, UriKind.Absolute, out var url))
                return null;
            text = url.AbsolutePath.Trim('/').Split('/')[0];
        }

        text = text.TrimStart('@').ToLowerInvariant();
        return UsernamePattern().IsMatch(text) ? text : null;
    }

    [GeneratedRegex("^[a-z0-9._]{1,30}$")]
    private static partial Regex UsernamePattern();
}
