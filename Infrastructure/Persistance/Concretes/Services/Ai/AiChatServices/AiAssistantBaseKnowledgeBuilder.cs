using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

internal static class AiAssistantBaseKnowledgeBuilder
{
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");

    internal static string BuildPromptText(IEnumerable<string?> knowledgeTexts)
    {
        ArgumentNullException.ThrowIfNull(knowledgeTexts);

        var sections = new List<string>
        {
            BuildRuntimeContextText()
        };

        sections.AddRange(knowledgeTexts.Where(static text => !string.IsNullOrWhiteSpace(text))!.Select(static text => text!.Trim()));

        return string.Join("\n\n", sections);
    }

    private static string BuildRuntimeContextText()
    {
        var today = DateTime.Today;
        var dayName = EnglishCulture.DateTimeFormat.GetDayName(today.DayOfWeek);
        var formattedDate = today.ToString("dd MMMM yyyy", EnglishCulture);

        return $$"""
Runtime context:
- Current date: {{formattedDate}}
- Current day: {{dayName}}
""";
    }
}
