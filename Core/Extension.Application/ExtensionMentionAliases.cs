using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Application;

/// <summary>
/// <c>ExtensionDefinition.Mention</c> alanının okunma biçimi.
/// Alanın sözleşmesinin parçası olduğu ve hem AI chat (Ai.Persistance) hem de extension
/// tool çözümlemesi (Extension.Persistance) tarafından aynı şekilde yorumlanması gerektiği için
/// implementasyon katmanında değil, burada tutulur.
/// </summary>
public static class ExtensionMentionAliases
{
    private static readonly char[] Separators = [',', ';', ' ', '\n', '\r', '\t'];

    /// <summary>
    /// Mention alanındaki takma adları normalize ederek döner (örn. "Trendyol, @TY" → "@trendyol", "@ty").
    /// </summary>
    public static IEnumerable<string> Parse(string? mention)
    {
        if (string.IsNullOrWhiteSpace(mention))
            return [];

        return mention
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .Where(token => !string.IsNullOrWhiteSpace(token));
    }

    /// <summary>
    /// Tek bir mention token'ını "@küçükharf" biçimine getirir.
    /// </summary>
    public static string Normalize(string? token)
    {
        var trimmed = token?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return string.Empty;

        return trimmed.StartsWith('@')
            ? trimmed.ToLowerInvariant()
            : $"@{trimmed.ToLowerInvariant()}";
    }
}
