using System.Collections.Generic;
using System.Linq;
using Ai.Application.Services;
using Extension.Application;
using Extension.Application.Services.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Şirketteki eklentinin koddaki araçlarını bulur; sohbet ve dışa aktarma aynı eşleşmeyi kullanır.</summary>
internal static class MarketplaceExtensionTools
{
    /// <summary>Eklenti kodunda araç yoksa mention takma adlarıyla tekrar dener; bulunamazsa boş liste.</summary>
    internal static IReadOnlyList<OpenAiTool> Resolve(IMarketplaceToolRouter router, AiChatExtensionInfo extension)
        => new[] { extension.Code }
            .Concat(ExtensionMentionAliases.Parse(extension.Mention))
            .Select(code => router.GetTools(code))
            .FirstOrDefault(tools => tools.Count > 0) ?? [];
}
