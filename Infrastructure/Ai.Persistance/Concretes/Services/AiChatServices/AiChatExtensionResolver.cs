using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Application.Services;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Kullanıcı mesajından hangi extension'ın kullanılacağını çözer:
/// "/reply {extension} {mesaj}" komutu, "@mention" ifadeleri veya şirketin varsayılan extension'ı.
/// Saf fonksiyondur; veri erişimi yapmaz.
/// </summary>
internal static class AiChatExtensionResolver
{
    private const string ReplyCommand = "/reply";
    private const string NoActiveExtensionError = "Şirket için aktif bir extension bulunamadı.";

    private static readonly Regex MentionRegex = new(@"@[a-zA-Z0-9_]+", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly char[] AliasSeparators = [',', ';', ' ', '\n', '\r', '\t'];

    /// <summary>
    /// Çözümleme sonucu. IsSuccess=false ise Error dolu, Extension null'dur.
    /// </summary>
    internal sealed record Result(bool IsSuccess, string? Error, string EffectiveMessage, AiChatExtensionInfo? Extension)
    {
        public static Result Fail(string error, string message) => new(false, error, message, null);
    }

    internal static Result Resolve(string message, IReadOnlyList<AiChatExtensionInfo> activeExtensions)
    {
        var effectiveMessage = message;
        string? explicitCode = null;

        if (TryParseReplyCommand(message, out var codeFromReply, out var messageFromReply, out var replyError))
        {
            if (replyError is not null)
                return Result.Fail(replyError, message);

            explicitCode = codeFromReply;
            effectiveMessage = messageFromReply;
        }
        else
        {
            var mentions = ExtractMentions(message);
            if (mentions.Count > 0)
            {
                if (activeExtensions.Count == 0)
                    return Result.Fail(NoActiveExtensionError, message);

                var matched = mentions
                    .Select(mention => activeExtensions.FirstOrDefault(extension => IsMentionMatch(extension, mention)))
                    .FirstOrDefault(extension => extension is not null);

                if (matched is null)
                    return Result.Fail($"Mesajdaki mention için aktif extension bulunamadı: {string.Join(", ", mentions)}", message);

                explicitCode = matched.Code;
            }
        }

        var selected = explicitCode is null
            ? activeExtensions.FirstOrDefault()
            : activeExtensions.FirstOrDefault(x => string.Equals(x.Code, explicitCode, StringComparison.OrdinalIgnoreCase));

        if (selected is null)
        {
            var error = explicitCode is null
                ? NoActiveExtensionError
                : $"'{explicitCode}' extension'ı şirket için aktif değil veya tanımlı değil.";

            return Result.Fail(error, effectiveMessage);
        }

        return new Result(true, null, effectiveMessage, selected);
    }

    /// <summary>
    /// Extension'ın mention alanındaki takma adları normalize ederek döner (örn. "@trendyol").
    /// </summary>
    internal static IEnumerable<string> ParseMentionAliases(string? mention)
    {
        if (string.IsNullOrWhiteSpace(mention))
            return [];

        return mention
            .Split(AliasSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeMentionToken)
            .Where(token => !string.IsNullOrWhiteSpace(token));
    }

    private static bool TryParseReplyCommand(string message, out string? extensionCode, out string effectiveMessage, out string? validationError)
    {
        extensionCode = null;
        effectiveMessage = message;
        validationError = null;

        if (string.IsNullOrWhiteSpace(message))
            return false;

        var trimmed = message.Trim();
        if (!trimmed.StartsWith(ReplyCommand, StringComparison.OrdinalIgnoreCase))
            return false;

        var parts = trimmed.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            validationError = "'/reply' komutunda extension zorunludur. Örnek: /reply trendyol Siparişimi kontrol et";
            return true;
        }

        if (parts.Length < 3 || string.IsNullOrWhiteSpace(parts[2]))
        {
            validationError = "'/reply' komutunda mesaj zorunludur. Örnek: /reply trendyol Siparişimi kontrol et";
            return true;
        }

        extensionCode = parts[1].Trim().TrimStart('/').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(extensionCode))
        {
            validationError = "'/reply' komutunda geçerli bir extension değeri gönderilmelidir.";
            return true;
        }

        effectiveMessage = parts[2].Trim();
        return true;
    }

    private static List<string> ExtractMentions(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return [];

        return MentionRegex.Matches(message)
            .Select(x => NormalizeMentionToken(x.Value))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsMentionMatch(AiChatExtensionInfo extension, string mention)
    {
        var normalizedMention = NormalizeMentionToken(mention);
        if (string.IsNullOrWhiteSpace(normalizedMention))
            return false;

        if (string.Equals(normalizedMention, NormalizeMentionToken(extension.Code), StringComparison.OrdinalIgnoreCase))
            return true;

        return ParseMentionAliases(extension.Mention)
            .Any(alias => string.Equals(normalizedMention, alias, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeMentionToken(string token)
    {
        var trimmed = token?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return string.Empty;

        return trimmed.StartsWith('@')
            ? trimmed.ToLowerInvariant()
            : $"@{trimmed.ToLowerInvariant()}";
    }
}
