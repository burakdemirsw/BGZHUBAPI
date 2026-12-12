using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.MarketplaceQuestions;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin hazır cevapları: şirketin ortak listesi. Bütün işlemler istek yapan kullanıcının
/// şirketiyle sınırlıdır; başka şirketin kaydı bulunamadı sayılır.
/// </summary>
public interface IMarketplaceQuestionCannedAnswerService
{
    /// <summary>Kullanıcının şirketinin hazır cevapları (pasifler dahil), aktifler önce, ada göre.</summary>
    Task<List<MarketplaceQuestionCannedAnswerResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevap ekler; kısayol şirket içinde tekil olmalı.</summary>
    Task<MarketplaceQuestionCannedAnswerResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionCannedAnswerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevabı günceller (aktif / pasif dahil).</summary>
    Task<MarketplaceQuestionCannedAnswerResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionCannedAnswerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevabı siler.</summary>
    Task DeleteAsync(Guid userId, MarketplaceQuestionCannedAnswerIdRequest request, CancellationToken cancellationToken = default);
}
