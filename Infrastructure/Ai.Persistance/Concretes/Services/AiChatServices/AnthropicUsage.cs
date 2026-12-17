#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Anthropic.Models.Messages;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Claude yanıtlarının token ve arama toplamı.</summary>
internal static class AnthropicUsage
{
    private const string ToolResultSuffix = "_tool_result";

    /// <summary>Toplamları sonuca yazar; hiç yanıt gelmediyse sonuç aynen döner.</summary>
    internal static AnthropicChatResult AddTo(AnthropicChatResult result, IReadOnlyList<Message> messages)
    {
        if (messages.Count == 0)
            return result;

        var cached = (int)messages.Sum(message => message.Usage.CacheReadInputTokens ?? 0);
        var written = (int)messages.Sum(message => message.Usage.CacheCreationInputTokens ?? 0);
        return result with
        {
            InputTokens = (int)messages.Sum(message => message.Usage.InputTokens) + cached + written,
            OutputTokens = (int)messages.Sum(message => message.Usage.OutputTokens),
            CachedTokens = cached,
            CacheWriteTokens = written,
            LongestPromptTokens = messages.Max(EstimateLongestPrompt),
            WebSearchCount = (int)messages.Sum(message => message.Usage.ServerToolUse?.WebSearchRequests ?? 0)
        };
    }

    /// <summary>
    /// Yanıt üretilirken çalışan istemlerin en uzunu. Claude yalnız toplamı verir: istem, Claude'un sunucusunda çalışan her
    /// araçta (arama, kod) uzar ve yeni kısmı bir kez ücretlenir, bu yüzden önbellekten okunmayan giriş ile ortalama istemin
    /// büyüğü alınır.
    /// </summary>
    private static int EstimateLongestPrompt(Message message)
    {
        var usage = message.Usage;
        var fresh = usage.InputTokens + (usage.CacheCreationInputTokens ?? 0);
        var total = fresh + (usage.CacheReadInputTokens ?? 0);
        var toolResultCount = message.Content.Count(block => AnthropicMessageMapper.TypeOf(block.Json)?.EndsWith(ToolResultSuffix, StringComparison.Ordinal) == true);
        return (int)(toolResultCount == 0 ? total : Math.Max(fresh, total / (toolResultCount + 1)));
    }
}
