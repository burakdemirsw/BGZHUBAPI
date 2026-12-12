using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>
/// AI Sohbet yanıtındaki listeyi Excel'e aktarır: ekranda ilk kayıtlar görünse de liste bütün sayfalarıyla yeniden okunur.
/// </summary>
public interface IAiChatExportService
{
    /// <summary>
    /// Yalnız kullanıcının kendi şirketindeki konuşmanın yanıtı ve şirketin izinli olduğu okuma aracı için dosya üretir.
    /// </summary>
    Task<AiChatExportFile> ExportAsync(Guid userId, AiChatExportRequest request, CancellationToken cancellationToken = default);
}
