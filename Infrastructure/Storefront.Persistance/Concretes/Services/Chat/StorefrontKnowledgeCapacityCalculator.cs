using System.Collections.Generic;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>Web Sitesi AI Asistanı'nın Bilgi Bankası doluluğu (sınır: <see cref="StorefrontChatOptions.MaxKnowledgeLength"/>).</summary>
public sealed class StorefrontKnowledgeCapacityCalculator(IOptions<StorefrontChatOptions> options) : IKnowledgeBaseCapacityCalculator
{
    public string AppCode => KnowledgeBaseApps.StorefrontAssistant;

    /// <inheritdoc />
    public KnowledgeBaseCapacityResponse Calculate(IReadOnlyList<KnowledgeBasePromptEntry> entries)
    {
        var maxLength = options.Value.MaxKnowledgeLength;
        var prompt = StorefrontKnowledgePrompt.Build(entries, maxLength);
        return new KnowledgeBaseCapacityResponse(maxLength, prompt.TotalLength, prompt.ExcludedCount);
    }
}
