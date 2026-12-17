#nullable enable

using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Claude isteğinin maliyeti: token'lar modelin, internet araması sağlayıcının fiyatıyla.</summary>
internal sealed record AnthropicPricing(AiChatModelInfo? Model, AiChatProviderSettings Provider)
{
    public decimal? CalculateCostUsd(AnthropicChatResult result) => Provider.AddWebSearchCost(
        Model?.CalculateCostUsd(result.InputTokens, result.OutputTokens, result.CachedTokens, result.CacheWriteTokens, result.LongestPromptTokens),
        result.WebSearchCount);
}
