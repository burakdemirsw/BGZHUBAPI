using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Extension.Application.DTOs.Company;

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
    /// Eklentinin bu şirkette kapalı olan araçlarını modele bildirir: araç sunulmadığı için model işi yapamaz; kullanıcıya
    /// "desteklenmiyor" demek yerine işlemin kapalı olduğunu ve nereden açılacağını söylesin. Kapalı araç yoksa <c>null</c>.
    /// </summary>
    internal static string? BuildClosedToolsInstruction(IReadOnlyList<OpenAiTool> codeTools, ExtensionToolAccess? toolAccess)
    {
        if (toolAccess is null || toolAccess.ClosedTools.Count == 0)
            return null;

        // Tabloda kalmış ama kodda artık olmayan araç kullanıcıya söylenmez
        var codeToolNames = codeTools.Select(tool => tool.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var closedTools = toolAccess.ClosedTools.Where(tool => codeToolNames.Contains(tool.ToolName)).ToList();
        if (closedTools.Count == 0)
            return null;

        var lines = new List<string>
        {
            "KAPALI İŞLEMLER: Aşağıdaki işlemler bu firmada kapalıdır. Kullanıcı bunlardan birini isterse işlemi yapma, " +
            "yapılmış gibi davranma; işlemin kapalı olduğunu söyle."
        };

        var companyCanEnable = closedTools.Where(tool => tool.CanCompanyEnable).Select(tool => tool.Title).ToList();
        if (companyCanEnable.Count > 0)
            lines.Add("- Firmanın açabilecekleri (AI Sohbet menüsündeki Araç İzinleri ekranından): " + string.Join("; ", companyCanEnable));

        var notReleased = closedTools.Where(tool => !tool.CanCompanyEnable).Select(tool => tool.Title).ToList();
        if (notReleased.Count > 0)
            lines.Add("- Henüz kullanıma açılmamış olanlar: " + string.Join("; ", notReleased));

        return string.Join("\n", lines);
    }

    /// <summary>
    /// Bilgi bankası kayıtlarını çalışma bilgisiyle (tarih) birleştirip tek bir sistem prompt'u üretir.
    /// </summary>
    internal static List<Prompt> BuildPrompts(Guid companyId, AiChatKnowledgeInfo knowledge, bool hasToolMatch, string? closedToolsInstruction = null)
    {
        ArgumentNullException.ThrowIfNull(knowledge);

        var instructions = knowledge.Instructions
            .Where(i => i.Condition is null || (Conditions.TryGetValue(i.Condition, out var applies) && applies(hasToolMatch)))
            .Select(i => i.Content);

        if (!string.IsNullOrWhiteSpace(closedToolsInstruction))
            instructions = instructions.Append(closedToolsInstruction);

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
