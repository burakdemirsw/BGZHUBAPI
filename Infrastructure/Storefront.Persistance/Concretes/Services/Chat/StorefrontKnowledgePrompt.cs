using System.Collections.Generic;
using System.Linq;
using Ai.Application.DTOs.KnowledgeBase;

namespace Storefront.Persistance.Concretes.Services.Chat;

/// <summary>
/// Bilgi Bankası kayıtlarının asistanın talimatına giren hâli: önce talimatlar, sonra bilgiler; toplam sınırı aşmayacak
/// kadar. Sınıra sığmayan bilgiler atılmaz: asistana başlıklarıyla verilir, içeriğini gerekince okur
/// (StorefrontKnowledgeSearchTool). Sığmayan talimat kullanılmaz. Politikalar ayrı verilir, sınıra sayılmaz. Asistan ve
/// ekrandaki doluluk göstergesi aynı hesabı kullanır.
/// </summary>
/// <param name="Instructions">Sığan talimatların metni.</param>
/// <param name="Knowledge">Sığan bilgilerin metni.</param>
/// <param name="Overflow">Sığmayan bilgiler, sırasıyla; asistan bunları arayarak okur.</param>
/// <param name="TotalLength">Sığmayanlarla birlikte bütün kayıtların karakter sayısı.</param>
/// <param name="ExcludedCount">Sığmadığı için talimata girmeyen kayıt sayısı.</param>
public sealed record StorefrontKnowledgePrompt(
    IReadOnlyList<string> Instructions,
    IReadOnlyList<string> Knowledge,
    IReadOnlyList<KnowledgeBasePromptEntry> Overflow,
    int TotalLength,
    int ExcludedCount)
{
    public static StorefrontKnowledgePrompt Build(IReadOnlyList<KnowledgeBasePromptEntry> entries, int maxLength)
    {
        var instructions = entries.Where(e => e.Usage == KnowledgeBaseUsages.Instruction).Select(e => $"- {e.Content}\n").ToList();
        var knowledgeEntries = entries.Where(e => e.Usage == KnowledgeBaseUsages.Knowledge).ToList();
        var knowledge = knowledgeEntries.Select(e => $"### {e.Title}\n{e.Content}\n").ToList();

        var remaining = maxLength;
        var fittingInstructions = TakeFitting(instructions, ref remaining);
        var fittingKnowledge = TakeFitting(knowledge, ref remaining);

        return new StorefrontKnowledgePrompt(
            fittingInstructions,
            fittingKnowledge,
            knowledgeEntries.Skip(fittingKnowledge.Count).ToList(),
            instructions.Sum(b => b.Length) + knowledge.Sum(b => b.Length),
            instructions.Count + knowledge.Count - fittingInstructions.Count - fittingKnowledge.Count);
    }

    /// <summary>Kayıtları sığdığı kadar alır; sığmayan kayıttan sonrası alınmaz (sıra firmanın verdiği önemdir).</summary>
    private static List<string> TakeFitting(List<string> blocks, ref int remaining)
    {
        var fitting = new List<string>();
        foreach (var block in blocks)
        {
            if (block.Length > remaining)
                break;
            fitting.Add(block);
            remaining -= block.Length;
        }
        return fitting;
    }
}
