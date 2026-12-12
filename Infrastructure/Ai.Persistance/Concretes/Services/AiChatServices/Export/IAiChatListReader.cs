using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>
/// AI Sohbet'in liste araçlarını bütün sayfalarıyla okur (Excel, özel raporlar). Şirketin eklentisinin açık, aracın
/// izinli ve okuma tipinde olduğu her çağrıda yeniden denetlenir; kullanıcıya bakılmaz, konuşma ya da rapor yetkisi
/// çağırana aittir.
/// </summary>
public interface IAiChatListReader
{
    /// <summary>Şirketin şu an okuyabildiği liste aracı; yoksa <c>AiChatExportToolUnavailable</c>.</summary>
    Task<OpenAiTool> GetToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken = default);

    /// <summary>Şirketin açık web sitesi / pazaryeri eklentilerinin izinli liste araçları.</summary>
    Task<List<OpenAiTool>> GetMarketplaceToolsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Listeyi verilen her argümanla bütün sayfalarıyla okur; araç kullanılamıyorsa <c>AiChatExportToolUnavailable</c>.</summary>
    Task<MarketplaceListResult> ReadAsync(
        Guid companyId,
        string toolName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default);
}
