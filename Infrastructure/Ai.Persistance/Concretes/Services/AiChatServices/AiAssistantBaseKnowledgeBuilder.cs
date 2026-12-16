using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Sistem prompt'unun metni: platform politikaları (en başta), çalışma bilgisi (bugünün tarihi), talimatlar ve bilgi
/// bankasındaki bilgiler. Tarih her turda hesaplanır; kayıtlara tarih yazılmaz.
/// </summary>
internal static class AiAssistantBaseKnowledgeBuilder
{
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    internal static string BuildPromptText(
        IEnumerable<KnowledgeBasePromptEntry> policies, IEnumerable<string> instructions, IEnumerable<KnowledgeBasePromptEntry> knowledge)
        => BuildSections(policies, instructions, knowledge, isRuntimeContextIncluded: true);

    /// <summary>
    /// Soru sürerken eklenen kayıtların metni (ör. açılan kaynağın Bilgi Bankası kayıtları); çalışma bilgisi talimatta zaten
    /// olduğu için yazılmaz.
    /// </summary>
    internal static string BuildAddedText(
        IEnumerable<KnowledgeBasePromptEntry> policies, IEnumerable<string> instructions, IEnumerable<KnowledgeBasePromptEntry> knowledge)
        => BuildSections(policies, instructions, knowledge, isRuntimeContextIncluded: false);

    private static string BuildSections(
        IEnumerable<KnowledgeBasePromptEntry> policies,
        IEnumerable<string> instructions,
        IEnumerable<KnowledgeBasePromptEntry> knowledge,
        bool isRuntimeContextIncluded)
    {
        ArgumentNullException.ThrowIfNull(policies);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(knowledge);

        var sections = new List<string>();
        if (KnowledgeBasePolicyPrompt.Build(policies) is { } policyText)
            sections.Add(policyText);
        if (isRuntimeContextIncluded)
            sections.Add(BuildRuntimeContextText());
        sections.AddRange(instructions.Where(static text => !string.IsNullOrWhiteSpace(text)).Select(static text => text.Trim()));

        var knowledgeLines = knowledge
            .Where(static k => !string.IsNullOrWhiteSpace(k.Content))
            .Select(static k => $"{k.Title.Trim()}:\n{k.Content.Trim()}")
            .ToList();
        if (knowledgeLines.Count > 0)
            sections.Add("BİLGİ BANKASI (firmanın bilgileri; cevaplarken bunları kullan, olmayan bilgiyi uydurma):\n\n" + string.Join("\n\n", knowledgeLines));

        return string.Join("\n\n", sections);
    }

    private static string BuildRuntimeContextText()
    {
        var today = DateTime.Today;
        return $"""
Çalışma bilgisi:
- Bugünün tarihi: {today.ToString("dd MMMM yyyy", TurkishCulture)}
- Gün: {TurkishCulture.DateTimeFormat.GetDayName(today.DayOfWeek)}
""";
    }
}
