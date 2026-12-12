using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Ai.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Sohbet turunun sistem talimatını üretir. Politikalar, talimatlar ve bilgiler kodda değil Bilgi Bankası'ndadır (AI Sohbet
/// uygulaması, genel + şirket kayıtları); burada yalnız sıraya dizilir ve koşullu talimatlar araç seçimine göre eklenir.
/// </summary>
internal static class AiChatInstructionBuilder
{
    /// <summary>
    /// Koşul kodu → talimatın bu turda eklenip eklenmeyeceği (parametre: soruya uygun araç bulundu mu). Tanınmayan
    /// koşuldaki talimat eklenmez.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Func<bool, bool>> Conditions =
        new Dictionary<string, Func<bool, bool>>(StringComparer.Ordinal)
        {
            [KnowledgeBaseConditions.NoToolMatch] = hasToolMatch => !hasToolMatch,
        };

    /// <summary>
    /// Bilgi bankası kayıtlarını çalışma bilgisiyle (tarih) birleştirip tek bir sistem prompt'u üretir.
    /// </summary>
    internal static List<Prompt> BuildPrompts(Guid companyId, AiChatKnowledgeInfo knowledge, bool hasToolMatch)
    {
        ArgumentNullException.ThrowIfNull(knowledge);

        var instructions = knowledge.Instructions
            .Where(i => i.Condition is null || (Conditions.TryGetValue(i.Condition, out var applies) && applies(hasToolMatch)))
            .Select(i => i.Content);

        return
        [
            new Prompt
            {
                Id = Guid.Empty,
                CompanyId = companyId,
                UserId = null,
                PromptText = AiAssistantBaseKnowledgeBuilder.BuildPromptText(knowledge.Policies, instructions, knowledge.Knowledge),
                ShortDescription = "Runtime assistant instructions",
                Order = 1,
                IsFirst = true
            }
        ];
    }
}
