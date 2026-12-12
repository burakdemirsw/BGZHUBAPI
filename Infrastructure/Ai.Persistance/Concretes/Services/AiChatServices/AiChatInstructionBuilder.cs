using System;
using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Extension.Application.DTOs.Company;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;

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
    /// Kullanıcıların kaydettirdiği özel sorguları modele bildirir. Sorgu yazma ve kaydetme adımları Bilgi Bankası'ndaki
    /// talimattadır. Sorgu yoksa <c>null</c>.
    /// </summary>
    /// <param name="canUpdate">Kullanıcı isteyince sorgu bu turda güncellenebilir mi.</param>
    internal static string? BuildSavedQueriesInstruction(NebimCustomQueryCatalog catalog, bool canUpdate)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (catalog.Queries.Count == 0)
            return null;

        var lines = new List<string>
        {
            "KAYITLI SORGULAR: Aşağıdaki özel sorguları kullanıcılar kaydettirdi. Soruya uyan varsa describe_tables ve yeni sorgu yazmadan " +
            "doğrudan run_custom_query ile o adı ve sorunun değerlerini vererek çalıştır. " +
            "Birden çok sorgu uyuyorsa, açıklamasında Bilgi Bankası'ndaki kuralı (ör. raporlara alınmayan ürün kodu) uyguladığı yazanı seç."
        };

        // Sorgu kuraldan önce yazılmış olabilir: tablo sorgunun ham sonucudur, kural ancak sorgu güncellenince tabloya yansır.
        if (canUpdate)
            lines.Add($"Sonuçta kurala uymayan kayıt çıkarsa cevabı kurala göre yaz ve kullanıcıya \"raporu güncelle\" derse tablonun da düzeleceğini söyle. " +
                $"Kullanıcı raporu güncellemeni isterse {NebimCustomQueryTools.Read} ile başla ve sorguyu aynı adla güncelle.");

        lines.AddRange(catalog.Queries.Select(query =>
            $"- {query.Name}: {ToSingleLine(query.Description)} | parametreler: {query.Parameters ?? "yok"} | kolonlar: {query.ResultColumns}"));

        if (catalog.HasMore)
            lines.Add("Liste en son kullanılanlardır; diğerleri Özel Sorgular ekranındadır ve adı söylenirse çalıştırılabilir.");

        return string.Join("\n", lines);
    }

    private static string ToSingleLine(string text)
        => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Bilgi bankası kayıtlarını çalışma bilgisiyle (tarih) birleştirip tek bir sistem prompt'u üretir.
    /// </summary>
    /// <param name="turnInstructions">Bu tura özel talimatlar (kapalı araçlar, kayıtlı sorgular); boş olan eklenmez.</param>
    internal static string BuildSystemPrompt(AiChatKnowledgeInfo knowledge, bool hasToolMatch, params string?[] turnInstructions)
    {
        ArgumentNullException.ThrowIfNull(knowledge);

        var instructions = knowledge.Instructions
            .Where(i => i.Condition is null || (Conditions.TryGetValue(i.Condition, out var applies) && applies(hasToolMatch)))
            .Select(i => i.Content)
            .Concat(turnInstructions.Where(instruction => !string.IsNullOrWhiteSpace(instruction)).Select(instruction => instruction!));

        return AiAssistantBaseKnowledgeBuilder.BuildPromptText(knowledge.Policies, instructions, knowledge.Knowledge);
    }
}
