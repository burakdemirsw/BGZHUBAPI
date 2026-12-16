using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>
/// AI Sohbet'in özel rapor aracı. Eklentinin değil sohbetin aracıdır (Araç İzinleri'nde yer almaz); okuduğu her kaynağın
/// izni ayrıca denetlenir.
/// </summary>
public interface IAiReportChatTool
{
    /// <summary>Aracın tanımı; şirketin rapora kaynak olacak liste aracı yoksa null.</summary>
    /// <param name="offeredTools">Bu turda modele sunulan diğer araçlar.</param>
    /// <param name="isErp">Konuşulan eklenti ERP'dir; sorguları da rapora kaynak olabilir.</param>
    Task<OpenAiTool?> GetToolAsync(Guid companyId, IReadOnlyList<OpenAiTool> offeredTools, bool isErp, CancellationToken cancellationToken = default);

    bool IsReportTool(string toolName);

    /// <summary>
    /// Raporu hesaplar; istendiyse kısayol olarak kaydeder. Tarif hatası modele başarısız sonuç olarak döner; model düzeltip
    /// yeniden dener.
    /// </summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(AiReportChatContext context, string argumentsJson, CancellationToken cancellationToken = default);
}

/// <summary>Raporun hazırlandığı sohbet.</summary>
/// <param name="UserId">Soran kullanıcı; rapor kısayol olarak onun adına kaydedilir. Bilinmiyorsa kısayol kaydedilmez.</param>
public sealed record AiReportChatContext(Guid CompanyId, Guid? UserId, Guid ConversationId);
