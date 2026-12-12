using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>Soru &amp; Cevap Merkezi raporu; şirket her zaman istek yapan kullanıcının şirketidir.</summary>
public interface IMarketplaceQuestionReportService
{
    /// <summary>Aralıktaki soruların cevaplanma performansı, cevap kaynakları, konular ve en çok soru alan ürünler.</summary>
    Task<MarketplaceQuestionReportResponse> GetReportAsync(MarketplaceQuestionReportRequest request, Guid userId, CancellationToken cancellationToken = default);
}
