using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;

namespace Ai.Application.Services;

/// <summary>
/// Uygulamaların (AI Sohbet, Soru &amp; Cevap Merkezi, Web Sitesi AI Asistanı) ne kadar AI kullandığı
/// (dbo.AiRequestLogs). Şirket kullanıcısı yalnız kendi şirketini ve maliyetsiz görür; bütün şirketler ve maliyet yalnız
/// Sistem Yöneticisi'ne döner.
/// </summary>
public interface IAiAppUsageReportService
{
    Task<AiAppUsageReportResponse> GetReportAsync(Guid userId, AiAppUsageReportRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tek sohbetin / sorunun AI maliyeti ve istekleri. Şirket ve rol denetimi yapmaz: yalnız Sistem Yöneticisi'ne açık
    /// uçtan çağrılır.
    /// </summary>
    Task<AiRecordUsageResponse> GetRecordUsageAsync(AiRecordUsageRequest request, CancellationToken cancellationToken = default);
}
