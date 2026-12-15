#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ai.Application.Services;
using Extension.Application;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Kullanıcının mesajda seçtiği veri kaynaklarını çözer: "@mention" ifadeleri ya da "/reply {extension} {mesaj}" komutu.
/// Kaynak seçmek zorunlu değildir; seçilmediyse model soruya göre açar (<see cref="AiChatDataSourceTool"/>).
/// Saf fonksiyondur; veri erişimi yapmaz.
/// </summary>
internal static class AiChatExtensionResolver
{
    private const string ReplyCommand = "/reply";

    // E-posta adresindeki @ etiket değildir
    private static readonly Regex MentionRegex = new(@"(?<![\w.+-])@[a-zA-Z0-9_]+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <param name="Selected">Kullanıcının seçtiği kaynaklar, yazıldığı sırayla; seçmediyse boş.</param>
    internal sealed record Result(string? Error, string EffectiveMessage, IReadOnlyList<AiChatExtensionInfo> Selected)
    {
        public bool IsSuccess => Error is null;
    }

    internal static Result Resolve(string message, IReadOnlyList<AiChatExtensionInfo> activeExtensions)
    {
        if (!TryParseReplyCommand(message, out var extensionCode, out var messageFromReply, out var replyError))
            return new Result(null, message, FindMentioned(message, activeExtensions));
        if (replyError is not null)
            return new Result(replyError, message, []);

        var selected = activeExtensions.FirstOrDefault(extension => string.Equals(extension.Code, extensionCode, StringComparison.OrdinalIgnoreCase));
        return selected is null
            ? new Result($"'{extensionCode}' extension'ı şirket için aktif değil veya tanımlı değil.", messageFromReply, [])
            : new Result(null, messageFromReply, [selected]);
    }

    /// <summary>Metindeki etiketlerin eklentileri, yazıldığı sırayla. Tanınmayan etiket yok sayılır.</summary>
    internal static List<AiChatExtensionInfo> FindMentioned(string? message, IReadOnlyList<AiChatExtensionInfo> activeExtensions)
    {
        if (string.IsNullOrWhiteSpace(message))
            return [];

        return MentionRegex.Matches(message)
            .Select(match => ExtensionMentionAliases.Normalize(match.Value))
            .Where(mention => !string.IsNullOrWhiteSpace(mention))
            .Select(mention => activeExtensions.FirstOrDefault(extension => IsMentionMatch(extension, mention)))
            .OfType<AiChatExtensionInfo>()
            .DistinctBy(extension => extension.ExtensionId)
            .ToList();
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

    private static bool IsMentionMatch(AiChatExtensionInfo extension, string mention)
        => string.Equals(mention, ExtensionMentionAliases.Normalize(extension.Code), StringComparison.OrdinalIgnoreCase)
            || ExtensionMentionAliases.Parse(extension.Mention).Any(alias => string.Equals(mention, alias, StringComparison.OrdinalIgnoreCase));
}
