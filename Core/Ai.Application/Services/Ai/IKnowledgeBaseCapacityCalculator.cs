using System.Collections.Generic;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI'a verilen bilgi bankası metnine toplam sınır koyan uygulamanın doluluk hesabı (Bilgi Bankası ekranındaki
    /// gösterge). Sınırı olan uygulama kendi katmanında kaydeder; kaydı olmayan uygulamada gösterge görünmez.
    /// </summary>
    public interface IKnowledgeBaseCapacityCalculator
    {
        /// <summary>Uygulamanın kodu (<see cref="KnowledgeBaseApps"/>).</summary>
        string AppCode { get; }

        /// <summary>Kayıtlar AI'a verildiği sırayla gelir (<see cref="IKnowledgeBaseService.GetPromptEntriesAsync"/>).</summary>
        KnowledgeBaseCapacityResponse Calculate(IReadOnlyList<KnowledgeBasePromptEntry> entries);
    }
}
