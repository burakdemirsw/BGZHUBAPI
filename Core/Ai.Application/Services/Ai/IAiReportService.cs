using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;

namespace Ai.Application.Services;

/// <summary>
/// AI Sohbet'ten kaydedilen özel raporlar. Kullanıcı kendi raporlarını ve şirketinde paylaşılanları görür; raporu yalnız
/// yazan değiştirir ve siler. Başka şirketin raporu bulunamadı sayılır.
/// </summary>
public interface IAiReportService
{
    /// <summary>Yanıttaki rapor ya da listenin kaydetme penceresindeki ilk değerleri.</summary>
    Task<AiReportDraftResponse> GetDraftAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Yanıttaki özel raporun Excel dosyası; kaydetmek gerekmez.</summary>
    Task<AiChatExportFile> ExportMessageAsync(Guid userId, AiReportMessageRequest request, CancellationToken cancellationToken = default);

    Task<AiReportResponse> SaveAsync(Guid userId, SaveAiReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbette hazırlanan raporu kullanıcının kendi raporu olarak kaydeder. Tarif istemciden alınmaz; sohbetin araçları
    /// sunucuda kurdukları tarifi verir.
    /// </summary>
    Task<AiReportResponse> SaveFromChatAsync(Guid userId, Guid conversationId, string name, AiReportDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbette hazırlanan raporu AI Sohbet kısayolu olarak kaydeder ("/ad" yazılınca AI'sız çalışır). Kullanıcının aynı adlı
    /// kısayolu varsa onun adı ve tarifi değişir, zamanlamaları kalır.
    /// </summary>
    Task<AiReportShortcutSaveResult> SaveShortcutAsync(
        Guid userId, Guid conversationId, string command, string name, AiReportDefinition definition, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının kısayolları ve şirketinde paylaşılan kısayollu raporlar; aynı ad bir kez, kullanıcının kendisininki.</summary>
    Task<List<AiReportShortcutResponse>> GetShortcutsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Raporun kısayolunu değiştirir ya da kaldırır; yalnız raporu yazan.</summary>
    Task<AiReportResponse> SetCommandAsync(Guid userId, Guid reportId, SetAiReportCommandRequest request, CancellationToken cancellationToken = default);

    Task<List<AiReportResponse>> GetReportsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<AiReportResponse> GetReportAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default);

    Task<AiReportResponse> UpdateAsync(Guid userId, Guid reportId, UpdateAiReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>Raporu zamanlamalarıyla birlikte siler.</summary>
    Task DeleteAsync(Guid userId, Guid reportId, CancellationToken cancellationToken = default);

    /// <summary>Kaynak listeleri okuyup raporu hesaplar.</summary>
    Task<AiReportResultResponse> RunAsync(Guid userId, Guid reportId, RunAiReportRequest request, CancellationToken cancellationToken = default);

    Task<AiChatExportFile> ExportAsync(Guid userId, Guid reportId, RunAiReportRequest request, CancellationToken cancellationToken = default);
}
