using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// Yalnız okuyan sohbette (müşteri kaydına bağlı) modele sunulabilecek araçlar. Sunulmayan araç çalıştırılmaz
/// (<see cref="AiChatService"/>).
/// </summary>
internal static class AiChatReadOnlyTools
{
    /// <summary>
    /// Koddaki eklenti araçlarından okuyanlar. Aracın adı da açıklaması da okuma demelidir: açıklamasına yazma ifadesi
    /// konması unutulan bir araç buradan geçmesin.
    /// </summary>
    internal static IReadOnlyList<OpenAiTool> Filter(IReadOnlyList<OpenAiTool> codeTools)
        => codeTools.Where(tool => IsRead(tool) && ExtensionToolTypes.FromToolName(tool.Name) == ExtensionToolTypes.Read).ToList();

    /// <summary>ERP araçlarından okuyanlar; bu araçların adı serbesttir, tipi açıklamasından okunur.</summary>
    internal static NebimToolSelectionResponse Filter(NebimToolSelectionResponse selection)
        => new(selection.Tools.Where(IsRead).ToList());

    private static bool IsRead(OpenAiTool tool) => ExtensionToolTypes.FromDescription(tool.Description) == ExtensionToolTypes.Read;
}
